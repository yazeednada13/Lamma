// Central HTTP client for the Lamma API (API-DESIGN §2–§6).
// - Same-origin requests with cookies (Identity cookie auth, D-077).
// - Every unsafe request carries the antiforgery token as X-XSRF-TOKEN; the token is fetched lazily,
//   cached, and re-fetched once automatically if the server reports `security.csrf`.
// - Errors are RFC 9457 ProblemDetails, surfaced as a typed ApiError with field errors.

export const API_BASE = "/api/v1";

export interface ProblemBody {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  code?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
  /** Extra members of a specific error (e.g. `existingCustomerId` on `customer.duplicate_phone`). */
  [extension: string]: unknown;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly fieldErrors: Record<string, string[]>;
  readonly traceId?: string;
  /** The full ProblemDetails body, for error-specific extensions. */
  readonly problem: ProblemBody;

  constructor(status: number, code: string, message: string, fieldErrors: Record<string, string[]> = {}, traceId?: string, problem: ProblemBody = {}) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
    this.fieldErrors = fieldErrors;
    this.traceId = traceId;
    this.problem = problem;
  }

  get isNetworkError(): boolean {
    return this.status === 0;
  }

  /** First message for a camelCase field key, if any. */
  fieldError(field: string): string | undefined {
    return this.fieldErrors[field]?.[0];
  }
}

export const GENERIC_ERROR = "صار خطأ غير متوقع. جرّب كمان مرة بعد شوي.";
export const NETWORK_ERROR = "النت مقطوع أو السيرفر مش متاح. تأكد من الاتصال وجرّب كمان مرة.";

export interface RequestOptions {
  signal?: AbortSignal;
  /** Sent as Idempotency-Key for operations that must not be applied twice (Phase 5+). */
  idempotencyKey?: string;
}

type HttpMethod = "GET" | "POST" | "PUT" | "PATCH" | "DELETE";

let csrfToken: string | null = null;
let csrfInFlight: Promise<string> | null = null;
let unauthorizedHandler: (() => void) | null = null;

/** Antiforgery tokens are bound to the signed-in identity: reset after sign-up, login and logout. */
export function resetCsrfToken(): void {
  csrfToken = null;
  csrfInFlight = null;
}

/** Called when the session is gone (401 auth.unauthenticated), so the app can return to login. */
const errorListeners = new Set<(error: ApiError) => void>();

/**
 * Listens to every API error (after the CSRF retry), e.g. to react to one error code anywhere in the app.
 * Returns the unsubscribe function. Listeners must not throw.
 */
export function onApiError(listener: (error: ApiError) => void): () => void {
  errorListeners.add(listener);
  return () => errorListeners.delete(listener);
}

export function setUnauthorizedHandler(handler: (() => void) | null): void {
  unauthorizedHandler = handler;
}

async function fetchCsrfToken(): Promise<string> {
  const response = await safeFetch(apiUrl("/auth/antiforgery"), { method: "GET", headers: { Accept: "application/json" } });
  if (!response.ok) {
    throw await toApiError(response);
  }

  const body = (await response.json()) as { token: string };
  return body.token;
}

async function getCsrfToken(): Promise<string> {
  if (csrfToken) {
    return csrfToken;
  }

  csrfInFlight ??= fetchCsrfToken()
    .then((token) => {
      csrfToken = token;
      return token;
    })
    .finally(() => {
      csrfInFlight = null;
    });
  return csrfInFlight;
}

/** Absolute same-origin URL (identical to a relative URL in the browser; required by fetch outside it). */
function apiUrl(path: string): string {
  return new URL(`${API_BASE}${path}`, window.location.origin).toString();
}

async function safeFetch(url: string, init: RequestInit): Promise<Response> {
  try {
    return await fetch(url, { credentials: "same-origin", ...init });
  } catch (error) {
    if (error instanceof DOMException && error.name === "AbortError") {
      throw error;
    }

    throw new ApiError(0, "network.offline", NETWORK_ERROR);
  }
}

async function toApiError(response: Response): Promise<ApiError> {
  let problem: ProblemBody;
  try {
    const text = await response.text();
    problem = text ? (JSON.parse(text) as ProblemBody) : {};
  } catch {
    problem = {};
  }

  return new ApiError(
    response.status,
    problem.code ?? `http.${response.status}`,
    problem.detail ?? GENERIC_ERROR,
    problem.errors ?? {},
    problem.traceId,
    problem,
  );
}

export async function apiRequest<T>(method: HttpMethod, path: string, body?: unknown, options: RequestOptions = {}): Promise<T> {
  const unsafe = method !== "GET";

  const send = async (allowCsrfRetry: boolean): Promise<T> => {
    const isForm = typeof FormData !== "undefined" && body instanceof FormData;
    const headers: Record<string, string> = { Accept: "application/json" };
    if (body !== undefined && !isForm) {
      headers["Content-Type"] = "application/json"; // multipart sets its own boundary header
    }

    if (unsafe) {
      headers["X-XSRF-TOKEN"] = await getCsrfToken();
    }

    if (options.idempotencyKey) {
      headers["Idempotency-Key"] = options.idempotencyKey;
    }

    const response = await safeFetch(apiUrl(path), {
      method,
      headers,
      body: body === undefined ? undefined : isForm ? (body as FormData) : JSON.stringify(body),
      signal: options.signal,
    });

    if (response.ok) {
      if (response.status === 204 || response.status === 202) {
        return undefined as T;
      }

      const text = await response.text();
      return (text ? JSON.parse(text) : undefined) as T;
    }

    const error = await toApiError(response);
    if (unsafe && allowCsrfRetry && error.code === "security.csrf") {
      resetCsrfToken();
      return send(false);
    }

    if (error.status === 401 && error.code === "auth.unauthenticated") {
      unauthorizedHandler?.();
    }

    errorListeners.forEach((listener) => listener(error));
    throw error;
  };

  return send(true);
}

/** A private file (e.g. a payment proof) as a Blob, with the session cookie; errors become ApiError. */
async function getBlob(path: string): Promise<Blob> {
  const response = await safeFetch(apiUrl(path), { method: "GET" });
  if (!response.ok) {
    throw await toApiError(response);
  }

  return response.blob();
}

export const api = {
  /** A private file as a Blob (show it through URL.createObjectURL). */
  blob: getBlob,
  get: <T>(path: string, options?: RequestOptions) => apiRequest<T>("GET", path, undefined, options),
  post: <T>(path: string, body?: unknown, options?: RequestOptions) => apiRequest<T>("POST", path, body, options),
  put: <T>(path: string, body?: unknown, options?: RequestOptions) => apiRequest<T>("PUT", path, body, options),
  delete: <T>(path: string, options?: RequestOptions) => apiRequest<T>("DELETE", path, undefined, options),
  /** Multipart PUT (e.g. a product image). */
  upload: <T>(path: string, form: FormData, options?: RequestOptions) => apiRequest<T>("PUT", path, form, options),
};

/**
 * The server trace id of an unexpected failure (5xx), for the error screen (12.B4); null for ordinary errors such as
 * validation or not-found, which the message already explains.
 */
export function errorReference(error: unknown): string | null {
  return error instanceof ApiError && error.status >= 500 && error.traceId ? error.traceId : null;
}

/** Turns any thrown value into a user-safe Arabic message. */
export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message;
  }

  return GENERIC_ERROR;
}
