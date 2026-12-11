// End-to-end test of the Workflow service on a running cluster, over real HTTP, Oracle and Kafka: a definition is
// imported and published, then cases go through a task, a job with a retry, a message, a timer, a suspension and a
// business failure, on however many pods the service runs. It runs inside the cluster, in the qa-k6 pod that the
// development cluster's own test tooling starts with the qa-admin test account (QA_USER and QA_PASSWORD come from the
// Secret qa-credentials, so nobody types a password):
//   kubectl -n company exec -i qa-k6 -- sh -c 'mkdir -p /tmp/qa && cat > /tmp/qa/workflow.js' < workflow.js
//   kubectl -n company exec qa-k6 -- k6 run --quiet --no-color /tmp/qa/workflow.js
// Sign-in goes through the edge and Web.Bff, as a browser does; Workflow is called at its own Service, so the test
// does not depend on the gateway route. The role "QA all permissions" is brought to the whole permission catalog
// first, as its own bootstrap does, because Workflow's permissions are new to it.
import http from 'k6/http';
import { sleep } from 'k6';
import encoding from 'k6/encoding';
import exec from 'k6/execution';

export const options = { vus: 1, iterations: 1 };

const EDGE = __ENV.BASE || 'http://edge.company.svc.cluster.local:8080';
const WORKFLOW = __ENV.WORKFLOW || 'http://workflow-api.company.svc.cluster.local';
// Must be one of the callbacks registered for web-bff; the test never follows it, it only reads code/state/iss.
const CALLBACK = __ENV.CALLBACK || 'http://localhost:8080/auth/callback';
const QA_ROLE = 'QA all permissions';
const KEY = 'qa.settlement';
const JOB_TYPE = 'qa.pay';
const GROUP = 'QA_CLERKS';
const JSON_HEADERS = { 'Content-Type': 'application/json', Accept: 'application/json, application/problem+json' };

const DOCUMENT = {
  schemaVersion: 1,
  key: KEY,
  owner: 'qa',
  name: { en: 'QA settlement', ar: 'تسوية الاختبار' },
  variables: { receipt: { type: 'object' }, note: { type: 'string' } },
  messages: [{ name: 'qa-confirmed', payload: { note: { type: 'string', required: true } } }],
  steps: [
    { code: 'START', kind: 'start', name: { en: 'Start', ar: 'البداية' } },
    { code: 'CHECK', kind: 'task', name: { en: 'Check', ar: 'تدقيق' },
      task: { title: { en: 'Check the invoice', ar: 'تدقيق الفاتورة' }, actors: { groups: [GROUP] }, sla: 'P1D' } },
    { code: 'PAY', kind: 'job', name: { en: 'Pay', ar: 'دفع' },
      job: { type: JOB_TYPE, resultInto: 'receipt', retries: 2, backoff: 'PT2S', timeout: 'PT10M' } },
    { code: 'CONFIRM', kind: 'wait', name: { en: 'Confirm', ar: 'تأكيد' } },
    { code: 'PAID', kind: 'end', name: { en: 'Paid', ar: 'مدفوع' }, outcome: 'PAID' },
    { code: 'REFUSED', kind: 'end', name: { en: 'Refused', ar: 'مرفوض' }, outcome: 'REFUSED' },
    { code: 'EXPIRED', kind: 'end', name: { en: 'Expired', ar: 'منتهي' }, outcome: 'EXPIRED' },
  ],
  transitions: [
    { code: 'BEGIN', from: 'START', to: 'CHECK', trigger: 'automatic', order: 1 },
    { code: 'OK', from: 'CHECK', to: 'PAY', trigger: 'manual', order: 1, name: { en: 'Pay it', ar: 'ادفع' } },
    { code: 'DONE', from: 'PAY', to: 'CONFIRM', trigger: 'jobCompleted', order: 1 },
    { code: 'NO_FUNDS', from: 'PAY', to: 'REFUSED', trigger: 'jobFailed', order: 2, errorCode: 'NO_FUNDS' },
    { code: 'CONFIRMED', from: 'CONFIRM', to: 'PAID', trigger: 'message', order: 1, message: 'qa-confirmed',
      effects: [{ do: 'setVariables', set: { note: { $: 'message.note' } } }] },
    { code: 'LATE', from: 'CONFIRM', to: 'EXPIRED', trigger: 'timer', order: 2, wait: 'PT6S' },
  ],
};

let token = null;
let passed = 0;

function stop(message) {
  console.log(`FAILED  ${message}`);
  exec.test.abort(message);
}

function ok(condition, name, detail) {
  if (!condition) stop(`${name}${detail ? ': ' + detail : ''}`);
  passed += 1;
  console.log(`ok      ${name}`);
}

function uuid() {
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = Math.floor(Math.random() * 16);
    return (c === 'x' ? r : (r & 0x3) | 0x8).toString(16);
  });
}

function param(url, name) {
  const match = url.match(new RegExp('[?&]' + name + '=([^&]*)'));
  return match ? decodeURIComponent(match[1]) : null;
}

function brief(response) {
  return `${response.status} ${String(response.body || '').slice(0, 300)}`;
}

/** The code flow with PKCE through Web.Bff; returns the access token. */
function signIn(user, password) {
  const jar = new http.CookieJar();
  const p = (extra) => Object.assign({ jar, redirects: 0 }, extra || {});
  let r = http.get(`${EDGE}/bff/auth/login?returnUrl=${encodeURIComponent(CALLBACK)}`, p());
  if (r.status !== 302) stop(`bff login ${r.status}`);
  r = http.get(r.headers.Location.startsWith('http') ? r.headers.Location : EDGE + r.headers.Location, p());
  if (r.status !== 302) stop(`authorize ${r.status}`);
  const returnUrl = param(r.headers.Location, 'returnUrl');
  r = http.post(`${EDGE}/identity/account/login`, JSON.stringify({ userName: user, password, returnUrl }), p({ headers: JSON_HEADERS }));
  if (r.status !== 200 || r.json().status !== 'Succeeded') stop(`sign-in as ${user} answered ${r.status}`);
  const next = r.json().returnUrl;
  r = http.get(next.startsWith('http') ? next : EDGE + next, p());
  if (r.status !== 302) stop(`authorize after sign-in ${r.status}`);
  const callback = r.headers.Location;
  r = http.post(`${EDGE}/bff/auth/token`, JSON.stringify({
    code: param(callback, 'code'), state: param(callback, 'state'), iss: param(callback, 'iss'),
  }), p({ headers: JSON_HEADERS }));
  if (r.status !== 200) stop(`token ${r.status}`);
  return r.json().accessToken;
}

function call(base, method, path, body, idempotencyKey) {
  const headers = Object.assign({}, JSON_HEADERS, { Authorization: `Bearer ${token}` });
  if (idempotencyKey) headers['Idempotency-Key'] = idempotencyKey;
  return http.request(method, base + path, body === undefined ? null : JSON.stringify(body), { headers, redirects: 0 });
}

const edge = (method, path, body) => call(EDGE, method, path, body);
const wf = (method, path, body, key) => call(WORKFLOW, method, path, body, key);

function waitFor(probe, seconds, every) {
  const started = Date.now();
  while ((Date.now() - started) / 1000 < seconds) {
    const found = probe();
    if (found) return found;
    sleep(every || 0.5);
  }
  return null;
}

function theCase(id) {
  const r = wf('GET', `/v1/cases/${id}`);
  if (r.status !== 200) stop(`reading case ${id}: ${brief(r)}`);
  return r.json();
}

function start(businessKey, name) {
  const r = wf('POST', '/v1/cases', { definitionKey: KEY, businessKey, variables: {} }, uuid());
  ok(r.status === 201 && r.json().created && r.json().case.step === 'CHECK' && r.json().case.tasks.length === 1, name, brief(r));
  return r.json().case;
}

/** Claims the task of the case and takes the manual transition: the case is at its job step afterwards. */
function check(started, name) {
  const task = started.tasks[0].id;
  let r = wf('POST', `/v1/tasks/${task}/claim`, undefined, uuid());
  if (r.status !== 200) stop(`${name}: claim ${brief(r)}`);
  r = wf('POST', `/v1/tasks/${task}/complete`, { transition: 'OK', comment: 'checked by the test' }, uuid());
  ok(r.status === 200 && theCase(started.id).step === 'PAY', name, brief(r));
}

/** A worker takes the job of this case, at this attempt, with a lease. */
function takeJob(caseId, attempt, seconds) {
  return waitFor(() => {
    const r = wf('POST', '/v1/jobs/activate', { types: [JOB_TYPE], max: 50, leaseSeconds: 30, worker: 'k6' });
    if (r.status !== 200) stop(`activate ${brief(r)}`);
    return r.json().jobs.find((job) => job.caseId === caseId && job.attempt === attempt);
  }, seconds || 20, 1);
}

export default function () {
  // ---- sign-in and permissions
  token = signIn(__ENV.QA_USER, __ENV.QA_PASSWORD);
  const me = JSON.parse(encoding.b64decode(token.split('.')[1], 'rawurl', 's')).sub;
  ok(Boolean(token) && Boolean(me), 'sign-in through the edge, Web.Bff and Identity');

  let r = edge('GET', '/api/authz/catalog');
  if (r.status !== 200) stop(`permission catalog ${brief(r)}`);
  const codes = r.json().flatMap((service) => service.permissions).filter((p) => !p.isDeprecated).map((p) => p.code).sort();
  const workflowCodes = codes.filter((code) => code.startsWith('Workflow.'));
  ok(workflowCodes.length >= 15, `AuthZ learned Workflow's permission manifest over Kafka (${workflowCodes.length} permissions)`);

  const roles = edge('GET', '/api/authz/roles?pageSize=200').json();
  const role = (roles.items || roles).find((x) => x.name === QA_ROLE);
  if (!role) stop(`role "${QA_ROLE}" is missing: run bootstrap_qa_admin.py once`);
  if (!(role.permissions.length === codes.length && codes.every((code) => role.permissions.includes(code)))) {
    r = edge('PUT', `/api/authz/roles/${role.id}`, { name: QA_ROLE, description: role.description, permissions: codes, version: role.version });
    if (r.status >= 300) stop(`updating role ${QA_ROLE}: ${brief(r)}`);
    console.log(`        role "${QA_ROLE}" brought to ${codes.length} permissions`);
  }
  const learned = waitFor(() => wf('GET', '/v1/definitions').status === 200, 120);
  ok(learned, "Workflow's permission cache has the caller's permissions (AuthZ -> Kafka -> Workflow)");
  ok(http.get(`${WORKFLOW}/v1/definitions`).status === 401, 'a call without a token is refused with 401');

  // ---- the caller as a person of the directory, and what earlier runs left open
  r = wf('PUT', `/v1/directory/qa/people/${me}`, { displayName: 'QA admin', groups: [{ code: GROUP }] });
  ok(r.status === 200, 'directory: the caller is a person with a group', brief(r));
  for (const open of wf('GET', '/v1/cases?take=200').json().filter((c) => c.definitionKey === KEY && c.closedAtUtc === null)) {
    wf('POST', `/v1/cases/${open.id}/cancel`, { reason: 'left by an earlier test run' }, uuid());
  }

  // ---- definition
  const importKey = uuid();
  r = wf('POST', '/v1/definitions', { document: DOCUMENT }, importKey);
  if (r.status !== 200) stop(`import ${brief(r)}`);
  const errors = r.json().findings.filter((f) => f.severity === 'Error');
  ok(errors.length === 0, 'definition imported as a draft, the validator finds no error', JSON.stringify(errors).slice(0, 600));
  const definition = r.json().definition;
  r = wf('POST', '/v1/definitions', { document: DOCUMENT }, importKey);
  ok(r.status === 200 && r.json().definition.id === definition.id && r.headers['Idempotent-Replayed'] === 'true',
    'the same Idempotency-Key answers the first response again', brief(r));
  r = wf('POST', `/v1/definitions/${definition.id}/publish`, undefined, uuid());
  ok(r.status === 200 && r.json().status === 'Published', `definition published (version ${definition.version})`, brief(r));

  const run = Date.now().toString(36);

  // ---- A: task, job with a retry, message
  const a = start(`${run}-A`, 'A: case started, its task is offered');
  r = wf('POST', '/v1/cases', { definitionKey: KEY, businessKey: `${run}-A`, variables: {} }, uuid());
  ok(r.status === 200 && r.json().created === false && r.json().case.id === a.id, 'A: the same business key answers the open case, no second case', brief(r));
  r = wf('GET', '/v1/tasks?view=available&take=200');
  ok(r.status === 200 && r.json().some((task) => task.caseId === a.id), 'A: the task is in the list the caller may claim', brief(r));
  check(a, 'A: task claimed and completed, the case is at its job');

  let job = takeJob(a.id, 1);
  ok(job && job.leaseToken, 'A: a worker takes the job with a lease');
  r = wf('POST', `/v1/jobs/${job.id}/fail`, { errorCode: 'GATEWAY', message: 'first try', retry: true, attempt: 1, leaseToken: job.leaseToken }, uuid());
  ok(r.status === 200 && theCase(a.id).step === 'PAY', 'A: a failed attempt keeps the case at the job', brief(r));
  job = takeJob(a.id, 2, 60);
  ok(job, 'A: the second attempt is offered after the wait (timer round on Oracle)');
  r = wf('POST', `/v1/jobs/${job.id}/complete`, { result: { paid: true }, leaseToken: job.leaseToken }, uuid());
  let now = theCase(a.id);
  ok(r.status === 200 && now.step === 'CONFIRM' && now.variables.receipt && now.variables.receipt.paid === true,
    'A: job completed, its result is in the variables', `${brief(r)} step ${now.step}`);

  const messageId = uuid();
  r = wf('POST', '/v1/messages', { messageId, name: 'qa-confirmed', caseId: a.id, payload: { note: 'seen' } }, uuid());
  now = theCase(a.id);
  ok(r.status === 200 && now.status === 'Completed' && now.outcome === 'PAID' && now.variables.note === 'seen',
    'A: the message moved the case to its end', `${brief(r)} status ${now.status} outcome ${now.outcome}`);
  r = wf('POST', '/v1/messages', { messageId, name: 'qa-confirmed', caseId: a.id, payload: { note: 'seen' } }, uuid());
  ok(r.status === 200 && r.json().outcome === 'Duplicate', 'A: the same message id again is a duplicate', brief(r));
  r = wf('GET', `/v1/cases/${a.id}/history`);
  ok(r.status === 200 && r.json().length >= 6, `A: history has every move (${r.status === 200 ? r.json().length : 0} rows)`, brief(r));

  // ---- B: timer
  const b = start(`${run}-B`, 'B: case started');
  check(b, 'B: task done');
  job = takeJob(b.id, 1);
  r = wf('POST', `/v1/jobs/${job.id}/complete`, { result: { paid: true }, leaseToken: job.leaseToken }, uuid());
  ok(r.status === 200 && theCase(b.id).step === 'CONFIRM', 'B: job done, the case waits', brief(r));
  const expired = waitFor(() => { const c = theCase(b.id); return c.status === 'Completed' ? c : null; }, 90, 1);
  ok(expired && expired.outcome === 'EXPIRED', 'B: the timer fired on its own and closed the case', expired ? expired.outcome : 'still waiting after 90 s');

  // ---- C: suspend, resume, cancel
  const c = start(`${run}-C`, 'C: case started');
  r = wf('POST', `/v1/cases/${c.id}/suspend`, { reason: 'test' }, uuid());
  ok(r.status === 200 && theCase(c.id).status === 'Suspended', 'C: case suspended', brief(r));
  r = wf('POST', `/v1/tasks/${c.tasks[0].id}/claim`, undefined, uuid());
  ok(r.status >= 400 && r.status < 500, `C: work on a suspended case is refused (${r.status})`, brief(r));
  r = wf('POST', `/v1/cases/${c.id}/resume`, { reason: 'test' }, uuid());
  ok(r.status === 200 && theCase(c.id).status === 'Running', 'C: case resumed', brief(r));
  r = wf('POST', `/v1/tasks/${c.tasks[0].id}/claim`, undefined, uuid());
  ok(r.status === 200, 'C: the task is claimed after the resume', brief(r));
  r = wf('POST', `/v1/cases/${c.id}/cancel`, { reason: 'test' }, uuid());
  ok(r.status === 200 && theCase(c.id).status === 'Cancelled', 'C: case cancelled', brief(r));

  // ---- D: a business failure of the job
  const d = start(`${run}-D`, 'D: case started');
  check(d, 'D: task done');
  job = takeJob(d.id, 1);
  r = wf('POST', `/v1/jobs/${job.id}/fail`, { errorCode: 'NO_FUNDS', message: 'no funds', leaseToken: job.leaseToken }, uuid());
  now = theCase(d.id);
  ok(r.status === 200 && now.status === 'Completed' && now.outcome === 'REFUSED', 'D: the error code took its own transition', `${brief(r)} outcome ${now.outcome}`);

  // ---- operations
  r = wf('GET', '/v1/operations/rounds');
  ok(r.status === 200 && r.json().length === 2, 'operations: the two background rounds are listed', brief(r));
  r = wf('POST', '/v1/operations/rounds/timers/run', undefined, uuid());
  ok(r.status === 200 && r.json().name === 'timers', 'operations: a round runs on request (the door for a scheduler outside)', brief(r));
  r = wf('GET', '/v1/incidents');
  ok(r.status === 200 && Array.isArray(r.json()), `operations: incidents are listed (${r.status === 200 ? r.json().length : '?'} open)`, brief(r));

  console.log(`PASSED  ${passed} checks, run ${run}, cases ${a.id} ${b.id} ${c.id} ${d.id}`);
}
