import { getAccessToken } from "../auth/auth";

/** An API failure with a message that is safe to show to the user. */
export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number
  ) {
    super(message);
    this.name = "ApiError";
  }
}

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

const baseUrl = (import.meta.env.VITE_API_BASE_URL ?? "").trim().replace(/\/$/, "");

const fallbackMessages: Record<number, string> = {
  401: "Your session has expired. Sign in again.",
  403: "You don't have permission to do that.",
  404: "The item no longer exists.",
  412: "Someone else changed this user. Reopen it to load the latest version.",
  413: "The file is too large. The limit is 5 MB.",
  429: "Too many requests. Try again later.",
  502: "The CV extraction service failed. Try again later.",
  503: "The CV extraction service is temporarily unavailable. Try again later.",
  504: "The CV extraction service did not respond in time. Try again later."
};

const readProblem = async (response: Response): Promise<ProblemDetails | null> => {
  const contentType = response.headers.get("content-type") ?? "";
  if (!contentType.includes("json")) {
    return null;
  }

  return (await response.json().catch(() => null)) as ProblemDetails | null;
};

const toApiError = async (response: Response): Promise<ApiError> => {
  const problem = await readProblem(response);
  const validationMessage = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;

  let message =
    problem?.detail ??
    validationMessage ??
    fallbackMessages[response.status] ??
    problem?.title ??
    `Request failed with status ${response.status}.`;

  const retryAfter = Number(response.headers.get("Retry-After"));
  if (response.status === 429 && Number.isFinite(retryAfter) && retryAfter > 0) {
    message = `${message.replace(/ Try again later\.?$/, "")} Try again in ${retryAfter} s.`;
  }

  return new ApiError(message, response.status);
};

/**
 * fetch() against the API: adds the bearer token, and turns non-2xx responses
 * (RFC 9457 problem details) and network failures into ApiError.
 */
export const apiFetch = async (path: string, init: RequestInit = {}): Promise<Response> => {
  const headers = new Headers(init.headers);
  headers.set("Accept", "application/json, application/problem+json");

  const token = await getAccessToken();
  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  }

  let response: Response;
  try {
    response = await fetch(`${baseUrl}${path}`, { ...init, headers });
  } catch (error) {
    if (error instanceof DOMException && error.name === "AbortError") {
      throw error;
    }

    throw new ApiError("Could not reach the server. Check your connection and try again.", 0);
  }

  if (!response.ok) {
    throw await toApiError(response);
  }

  return response;
};

export const isAbortError = (error: unknown) => error instanceof DOMException && error.name === "AbortError";

export const errorMessage = (error: unknown, fallback: string) =>
  error instanceof Error && error.message ? error.message : fallback;
