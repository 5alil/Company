/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_APP_NAME?: string;
  readonly VITE_API_BASE_URL?: string;
  readonly VITE_AUTH_BASE_URL?: string;
  readonly VITE_IDENTITY_BASE_URL?: string;
  readonly VITE_CLIENT_ERRORS_URL?: string;
  readonly VITE_DEFAULT_LOCALE?: 'ar' | 'en';
  readonly VITE_API_MOCKING?: 'true' | 'false';
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}

/** The build version (`0.0.0+7438c48`): package version + git short hash. Set by `define` in vite.config.ts. */
declare const __APP_VERSION__: string;
