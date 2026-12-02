import {
  InteractionRequiredAuthError,
  PublicClientApplication,
  type AccountInfo
} from "@azure/msal-browser";
import { ref } from "vue";

const clientId = import.meta.env.VITE_AZURE_CLIENT_ID?.trim() ?? "";
const tenantId = import.meta.env.VITE_AZURE_TENANT_ID?.trim() ?? "";
const apiScope = import.meta.env.VITE_API_SCOPE?.trim() ?? "";

/**
 * Sign-in is on only when all three settings are present. With none set, requests go out without
 * a token, which matches the API's Development auth bypass.
 */
export const authEnabled = Boolean(clientId && tenantId && apiScope);

const scopes = [apiScope];
let msal: PublicClientApplication | null = null;

/** The signed-in account, or null when auth is disabled. */
export const account = ref<AccountInfo | null>(null);

/**
 * Completes any pending redirect and makes sure someone is signed in.
 * Returns false when the page is navigating away to the sign-in page.
 */
export const initAuth = async (): Promise<boolean> => {
  const configured = [clientId, tenantId, apiScope].filter(Boolean).length;
  if (configured > 0 && configured < 3) {
    throw new Error(
      "Incomplete sign-in configuration: set VITE_AZURE_CLIENT_ID, VITE_AZURE_TENANT_ID and VITE_API_SCOPE together."
    );
  }

  if (!authEnabled) {
    return true;
  }

  msal = new PublicClientApplication({
    auth: {
      clientId,
      authority: `https://login.microsoftonline.com/${tenantId}`,
      redirectUri: window.location.origin
    },
    cache: { cacheLocation: "sessionStorage" }
  });

  await msal.initialize();
  const redirectResult = await msal.handleRedirectPromise();
  const active = redirectResult?.account ?? msal.getActiveAccount() ?? msal.getAllAccounts()[0] ?? null;

  if (!active) {
    await msal.loginRedirect({ scopes });
    return false;
  }

  msal.setActiveAccount(active);
  account.value = active;
  return true;
};

/** Access token for the API, or null when auth is disabled. */
export const getAccessToken = async (): Promise<string | null> => {
  if (!msal) {
    return null;
  }

  const active = msal.getActiveAccount();
  if (!active) {
    await msal.loginRedirect({ scopes });
    throw new Error("Redirecting to sign in...");
  }

  try {
    const result = await msal.acquireTokenSilent({ scopes, account: active });
    return result.accessToken;
  } catch (error) {
    if (error instanceof InteractionRequiredAuthError) {
      await msal.acquireTokenRedirect({ scopes, account: active });
      throw new Error("Redirecting to sign in...");
    }

    throw error;
  }
};

export const signOut = async () => {
  await msal?.logoutRedirect({ account: msal.getActiveAccount() ?? undefined });
};
