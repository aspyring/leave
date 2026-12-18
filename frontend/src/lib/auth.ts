import { apiRequest } from "@/lib/api";

export type CurrentUser = {
  id: number;
  displayName: string;
  email: string;
  role: "Employee" | "Manager";
};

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

export function currentUser(signal?: AbortSignal) {
  return apiRequest("/api/auth/me", { method: "GET", signal }).then(readIdentity);
}

export function login(email: string, password: string) {
  return apiRequest("/api/auth/login", {
    method: "POST",
    body: { email, password },
  }).then(readIdentity);
}

export async function logout() {
  const response = await apiRequest("/api/auth/logout", { method: "POST" });
  if (response.status !== 204) throw new Error("Unexpected sign-out response");
}
