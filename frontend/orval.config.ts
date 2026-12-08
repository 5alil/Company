import { defineConfig } from 'orval';

/**
 * One entry per backend service. Output goes to src/shared/api/generated/<service>/ and is never edited by hand.
 * Uncomment a service once it publishes its OpenAPI document through Web.Bff (YARP), then run `npm run generate:api`.
 * The URLs below are the expected shape; confirm them with the backend team.
 */
const service = (name: string, target: string) => ({
  input: { target },
  output: {
    target: `src/shared/api/generated/${name}/${name}.ts`,
    schemas: `src/shared/api/generated/${name}/model`,
    client: 'react-query' as const,
    httpClient: 'fetch' as const,
    mode: 'single' as const,
    clean: true,
    // Request paths become `/<service>/...`; httpClient prefixes VITE_API_BASE_URL (`/api`).
    baseUrl: `/${name}`,
    override: {
      mutator: { path: 'src/shared/api/httpClient.ts', name: 'httpRequest' },
      // httpRequest throws ApiError on non-2xx, so generated functions resolve to the body only.
      fetch: { includeHttpResponseReturnType: false },
      query: { signal: true },
    },
  },
});

// Web.Bff address, same variable as the Vite dev proxy (vite.config.ts). Default: the usual local gateway.
const bffUrl = process.env.BFF_URL ?? 'http://localhost:5016';

export default defineConfig({
  sales: service('sales', `${bffUrl}/api/sales/openapi/v1.json`),
  inventory: service('inventory', `${bffUrl}/api/inventory/openapi/v1.json`),
  identity: service('identity', `${bffUrl}/api/identity/openapi/v1.json`),
  authz: service('authz', `${bffUrl}/api/authz/openapi/v1.json`),
  // workflow: service('workflow', 'http://localhost:5016/api/workflow/openapi/v1.json'),
  // audit: service('audit', 'http://localhost:5016/api/audit/openapi/v1.json'),
});

// Keeps `service` referenced while every entry above is commented out.
export { service };
