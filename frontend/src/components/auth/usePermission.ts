"use client";

import { hasStaffPermission, type StaffPermission } from "@/lib/staffPermissions";
import { useAppSelector } from "@/store/hooks";

export function usePermission(permission: StaffPermission) {
  return useAppSelector(({ auth }) =>
    auth.status === "authenticated" && hasStaffPermission(auth.user, permission),
  );
}
