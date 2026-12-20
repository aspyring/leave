/** The address reached by the browser, not the internal Compose service name. */
const apiBaseUrl = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:8080";

/** Exposes the HTTP status without copying response content into an exception message. */
export class ApiError extends Error {
  /** Retains a 400 response for callers that recognise specific field validation problems. */
  constructor(public readonly status: number, public readonly validation?: Response) {
    super(`API request failed (${status})`);
  }
}

/**
 * Calls the API directly. The browser manages the HttpOnly cookie; scripts never read the token.
 * @param path - An API route relative to the configured backend origin.
 * @param options - Reads can be superseded. Writes carry only the supplied application fields.
 * @returns The successful response for the endpoint-specific decoder.
 * @throws ApiError for a non-success status. Transport errors and timeouts propagate separately. A
 * failed fetch does not establish whether a write committed.
 */
export async function apiRequest(
  path: `/api/${string}`,
  options: { method: "GET"; signal?: AbortSignal } | { method: "POST"; body?: object },
) {
  const headers = new Headers();
  if (options.method === "POST") {
    // The API checks this header and the browser-supplied Origin even on bodyless logout requests.
    headers.set("X-CSRF-Protection", "1");
    if (options.body) headers.set("Content-Type", "application/json");
  }

  // Bound every call, combining the timeout with lifecycle cancellation for reads. Never replay a timed-out
  // write.
  const timeout = AbortSignal.timeout(8000);
  const response = await fetch(new URL(path, apiBaseUrl), {
    credentials: "include",
    cache: "no-store",
    redirect: "error",
    method: options.method,
    headers,
    body: options.method === "POST" ? JSON.stringify(options.body) : undefined,
    signal: options.method === "GET" && options.signal
      ? AbortSignal.any([timeout, options.signal])
      : timeout,
  });
  if (!response.ok) throw new ApiError(response.status, response.status === 400 ? response : undefined);
  return response;
}
