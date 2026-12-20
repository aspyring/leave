import { apiRequest } from "@/lib/api";

/** Profile data for display and routing. The API independently checks the cookie and permissions. */
export type CurrentUser = {
  id: number;
  displayName: string;
  email: string;
  role: "Employee" | "Manager";
};

/**
 * Copies only known identity fields.
 * @throws Error if the response cannot identify one of the supported roles.
 */
async function readIdentity(response: Response): Promise<CurrentUser> {
  const data = await response.json();
  if (
    typeof data?.id !== "number" ||
    typeof data.displayName !== "string" ||
    typeof data.email !== "string" ||
    (data.role !== "Employee" && data.role !== "Manager")
  ) {
    throw new Error("Unexpected identity response");
  }
  const { id, displayName, email, role } = data;
  return { id, displayName, email, role };
}

/**
 * Asks the API which account the browser cookie currently identifies. A 401 is handled by the
 * session provider.
 */
export function currentUser(signal?: AbortSignal) {
  return apiRequest("/api/auth/me", { method: "GET", signal }).then(readIdentity);
}

/**
 * Submits credentials without persisting them in browser storage.
 * @returns The reported identity; a separate session read confirms cookie acceptance.
 */
export function login(email: string, password: string) {
  return apiRequest("/api/auth/login", {
    method: "POST",
    body: { email, password },
  }).then(readIdentity);
}

/**
 * Requests cookie deletion and checks the expected empty success status. This is not token
 * revocation.
 */
export async function logout() {
  const response = await apiRequest("/api/auth/logout", { method: "POST" });
  if (response.status !== 204) throw new Error("Unexpected sign-out response");
}
