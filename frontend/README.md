# Company — Frontend

Built from `FRONTEND-STRUCTURE.md`. Modules: `sales` (customers), `inventory` (warehouses), and the admin console
`authz-admin` (overview, roles, user roles, user permissions, permission catalog) and `identity-admin` (users,
sessions). The two admin modules set `navSection: 'common:nav.administration'`, so the sidebar shows them as one
**Administration** section.

## Run

```
npm install
npm run dev        # http://localhost:5173
```

The dev server proxies `/api`, `/bff` and `/identity/` (anchored, so `/identity-admin/...` pages stay with the SPA) to Web.Bff (`BFF_URL`, default `http://localhost:5016`), and you sign in for real on `/login` (Identity + Web.Bff must run, see the root README). `VITE_API_MOCKING=true` in `.env.development` serves the `/bff/auth` endpoints from MSW instead, to work on the UI without the backend.

| Script | What it does |
|---|---|
| `npm run dev` | Vite dev server |
| `npm run build` | Typecheck + production build to `dist/` |
| `npm test` | Vitest (jsdom + MSW) |
| `npm run lint` | ESLint (incl. folder boundaries) + stylelint |
| `npm run generate:api` | Orval: OpenAPI of Sales, Inventory, Identity and Authorization (through Web.Bff, which must run) → `src/shared/api/generated/<service>/` |
| `npm run generate:module -- <name>` | New business module |
| `npm run generate:feature -- <module> <feature> [page\|action]` | New feature slice + route |

## Differences from FRONTEND-STRUCTURE.md (to agree with the team)

1. `usePermissions` and `<Can>` are in `src/shared/auth/permissions.tsx`, not `app/auth/`. Features need `<Can>`, and §7 forbids modules from importing `app/`. `AuthProvider` fills the permissions context.
2. Route guards: modules can't import `RequirePermission` from `app/`, so a route declares `handle: { permission }` and `app/router/router.tsx` wraps it.
3. Added `src/app/modules.ts` (the list of mounted modules, read by the router and the sidebar) and `src/shared/types/module.ts` (the `AppModule` contract each `modules/<m>/index.ts` exports).
4. Added `app/layout/HomePage.tsx` (`/` redirects to the first menu item the user can open) and `app/errors/StatusPage.tsx` (shared layout for 404/403/error pages).
5. Generated types (`import type`) may be used anywhere in a feature, for example in component props. Runtime imports from `shared/api/generated` are still allowed only in a feature's `/api` folder.
6. Language and theme choices are not persisted. The rule "only tokenStorage touches localStorage" leaves no place to store them. Decide: a cookie, or a second allowed storage file.
7. `src/test/msw/browser.ts` (dev mocks) is not in the tree. It is loaded only when `VITE_API_MOCKING=true` and is excluded from production builds.

## Open items for the backend team

- Web.Bff auth contract: see the comment at the top of `src/app/auth/authApi.ts` (`/bff/auth/login|token|refresh|me|logout`, Identity's `/account/login|change-password`). Silent refresh lives in `shared/api/httpClient.ts` (`setSessionRefresher`, `refreshSession`).
- OpenAPI URL per service, routed through YARP (`orval.config.ts`).
- A `403` from any API call refetches `/bff/auth/me` (`onForbidden` in `shared/api/httpClient.ts`, used by
  `AuthProvider`), so the menu and route guards follow a removed role on the user's next action.
