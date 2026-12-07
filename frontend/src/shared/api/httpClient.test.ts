import { http, HttpResponse } from 'msw';
import { server } from '@test/setup';
import { CORRELATION_HEADER, httpRequest } from './httpClient';
import { ApiError } from './problemDetails';

describe('httpClient', () => {
  it('prefixes the API base URL and sends a correlation id', async () => {
    let correlationId: string | null = null;
    server.use(
      http.get('/api/ping', ({ request }) => {
        correlationId = request.headers.get(CORRELATION_HEADER);
        return HttpResponse.json({ ok: true });
      }),
    );

    await expect(httpRequest('/ping')).resolves.toEqual({ ok: true });
    expect(correlationId).toMatch(/^[0-9a-f-]{36}$/);
  });

  it('turns RFC 7807 responses into ApiError with field errors', async () => {
    server.use(
      http.post('/api/things', () =>
        HttpResponse.json(
          { title: 'Validation failed', status: 400, errors: { CustomerName: ['Required'] } },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );

    const error = await httpRequest('/things', { method: 'POST', body: '{}' }).catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(400);
    expect((error as ApiError).fieldErrors).toEqual({ customerName: 'Required' });
  });
});
