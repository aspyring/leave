import { EmployeeDashboard } from "@/components/employee-dashboard";
import { RoleHome } from "@/components/role-home";

export default function EmployeePage() {
  return <RoleHome role="Employee"><EmployeeDashboard /></RoleHome>;
}
