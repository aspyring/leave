import { EmployeeDashboard } from "@/components/employee-dashboard";
import { RoleHome } from "@/components/role-home";

/** Places personal history and submission inside the employee navigation guard. */
export default function EmployeePage() {
  return <RoleHome role="Employee"><EmployeeDashboard /></RoleHome>;
}
