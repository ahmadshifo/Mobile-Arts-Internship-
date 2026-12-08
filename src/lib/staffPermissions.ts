import type { StaffUser } from "@/store/slices/authSlice";
import { staffRoles, type StaffRole } from "@/types/staff";

const allStaff: readonly StaffRole[] = staffRoles;
const editors: readonly StaffRole[] = ["Admin", "Editor"];
const admins: readonly StaffRole[] = ["Admin"];

const rolesByPermission = {
  CanViewServices: allStaff,
  CanEditServices: editors,
  CanDeleteServices: admins,
  CanViewSubscribers: allStaff,
  CanUnsubscribeSubscribers: admins,
  CanManageUsers: admins,
};

export type StaffPermission = keyof typeof rolesByPermission;

export function hasStaffPermission(user: StaffUser | null, permission: StaffPermission) {
  return user !== null && !user.mustChangePassword && rolesByPermission[permission].includes(user.role);
}
