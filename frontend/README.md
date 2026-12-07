# Company — Frontend

Skeleton built from `FRONTEND-STRUCTURE.md`: folders, files, tooling and app wiring. Business features are stubs (marked `TODO`).

## Run

```
npm install
npm run dev        # http://localhost:5173
```

In development, `VITE_API_MOCKING=true` (`.env.development`) serves the auth endpoints from MSW, so you can sign in without the backend. Set it to `false` once Web.Bff routes `/api` and `/bff/auth`; the dev server proxies both to `BFF_URL` (default `http://localhost:5016`).

| Script | What it does |
|---|---|
| `npm run dev` | Vite dev server |
| `npm run build` | Typecheck + production build to `dist/` |
| `npm test` | Vitest (jsdom + MSW) |
| `npm run lint` | ESLint (incl. folder boundaries) + stylelint |
| `npm run generate:api` | Orval: OpenAPI → `src/shared/api/generated/<service>/` |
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

- Web.Bff auth contract: see the comment at the top of `src/app/auth/authApi.ts` (`/bff/auth/login|token|me|logout`).
- OpenAPI URL per service, routed through YARP. `orval.config.ts` has the expected entries commented out.
