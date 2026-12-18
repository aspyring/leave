const apiBaseUrl = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:8080";

export class ApiError extends Error {
  constructor(public readonly status: number, public readonly validation?: Response) {
    super(`API request failed (${status})`);
  }
}

export async function apiRequest(
  path: `/api/${string}`,
  options: { method: "GET"; signal?: AbortSignal } | { method: "POST"; body?: object },
) {
  const headers = new Headers();
  if (options.method === "POST") {
    headers.set("X-CSRF-Protection", "1");
    if (options.body) headers.set("Content-Type", "application/json");
  }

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
