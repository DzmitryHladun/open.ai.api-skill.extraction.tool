/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** API origin, e.g. http://localhost:5001. Empty means same origin. */
  readonly VITE_API_BASE_URL?: string;
  /**
   * Entra ID sign-in. Set all three to require sign-in; leave all empty when the API runs
   * with Auth:DisableInDevelopment=true.
   */
  readonly VITE_AZURE_CLIENT_ID?: string;
  readonly VITE_AZURE_TENANT_ID?: string;
  /** Delegated scope exposed by the API app registration, e.g. api://<api-client-id>/access_as_user. */
  readonly VITE_API_SCOPE?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}

declare module "*.vue" {
  import type { DefineComponent } from "vue";
  const component: DefineComponent<{}, {}, any>;
  export default component;
}
