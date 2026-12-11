namespace Workflow.TestSupport;

/// <summary>Definition documents the tests of every layer share.</summary>
public static class SampleDocuments
{
    /// <summary>A purchase: big amounts go to a manager first, then finance approves, a client system records it.</summary>
    public const string Purchase = """
        {
          "schemaVersion": 1,
          "key": "buying.purchase",
          "owner": "buying",
          "name": { "en": "Purchase", "ar": "شراء" },
          "variables": {
            "amount": { "type": "number", "required": true, "min": 0 },
            "note": { "type": "string", "maxLength": 20 },
            "rounds": { "type": "number" },
            "secret": { "type": "string", "sensitive": true },
            "record": { "type": "object" }
          },
          "reasonLists": { "REJECT": [ { "code": "BUDGET", "name": { "en": "Budget", "ar": "الميزانية" } } ] },
          "steps": [
            { "code": "START", "kind": "start", "name": { "en": "Start", "ar": "البداية" } },
            { "code": "ROUTE", "kind": "route", "name": { "en": "Route", "ar": "توجيه" } },
            { "code": "MANAGER", "kind": "task", "name": { "en": "Manager", "ar": "المدير" },
              "task": { "title": { "en": "Approve {vars.amount}", "ar": "اعتماد {vars.amount}" }, "actors": { "groups": ["MANAGERS"] }, "sla": "P2D" } },
            { "code": "FINANCE", "kind": "task", "name": { "en": "Finance", "ar": "المالية" },
              "task": { "title": { "en": "Pay", "ar": "صرف" }, "actors": { "groups": ["FINANCE"] }, "holderOnly": true } },
            { "code": "RECORD", "kind": "job", "name": { "en": "Record", "ar": "تسجيل" },
              "job": { "type": "buying.record-approval", "input": { "amount": { "$": "vars.amount" } }, "resultInto": "record" } },
            { "code": "APPROVED", "kind": "end", "name": { "en": "Approved", "ar": "معتمد" }, "outcome": "APPROVED" },
            { "code": "REJECTED", "kind": "end", "name": { "en": "Rejected", "ar": "مرفوض" }, "outcome": "REJECTED" }
          ],
          "transitions": [
            { "code": "BEGIN", "from": "START", "to": "ROUTE", "trigger": "automatic", "order": 1 },
            { "code": "BIG", "from": "ROUTE", "to": "MANAGER", "trigger": "automatic", "order": 1,
              "condition": { "field": "vars.amount", "op": "gt", "value": 1000 } },
            { "code": "SMALL", "from": "ROUTE", "to": "FINANCE", "trigger": "automatic", "order": 2 },
            { "code": "APPROVE", "from": "MANAGER", "to": "FINANCE", "trigger": "manual", "order": 1,
              "name": { "en": "Approve", "ar": "اعتماد" }, "rights": { "notStarter": true },
              "form": [ { "key": "note", "label": { "en": "Note", "ar": "ملاحظة" }, "type": "text" },
                        { "key": "secret", "label": { "en": "Secret", "ar": "سري" }, "type": "text" } ],
              "effects": [ { "do": "increment", "variable": "rounds" } ] },
            { "code": "REJECT", "from": "MANAGER", "to": "REJECTED", "trigger": "manual", "order": 2,
              "name": { "en": "Reject", "ar": "رفض" }, "requiresComment": true, "requiresReason": true, "reasonList": "REJECT" },
            { "code": "APPROVE", "from": "FINANCE", "to": "RECORD", "trigger": "manual", "order": 1,
              "name": { "en": "Approve", "ar": "اعتماد" }, "rights": { "notActorOf": ["MANAGER"] } },
            { "code": "RECORDED", "from": "RECORD", "to": "APPROVED", "trigger": "jobCompleted", "order": 1 },
            { "code": "FAILED", "from": "RECORD", "to": "REJECTED", "trigger": "jobFailed", "order": 2 }
          ]
        }
        """;
}
