import { ManagerDashboard } from "@/components/manager-dashboard";
import { RoleHome } from "@/components/role-home";

export default function ManagerPage() {
  return <RoleHome role="Manager"><ManagerDashboard /></RoleHome>;
}
