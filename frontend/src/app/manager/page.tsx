import { ManagerDashboard } from "@/components/manager-dashboard";
import { RoleHome } from "@/components/role-home";

/** Places the shared queue inside the manager navigation guard. */
export default function ManagerPage() {
  return <RoleHome role="Manager"><ManagerDashboard /></RoleHome>;
}
