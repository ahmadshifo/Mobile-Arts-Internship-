export const staffRoles = ["Admin", "Editor", "Viewer"] as const;
export type StaffRole = (typeof staffRoles)[number];

export type StaffAccount = {
  id: string;
  email: string;
  fullName: string;
  role: StaffRole | null;
  isEnabled: boolean;
  mustChangePassword: boolean;
  lastLoginAt: string | null;
};

export type CreateStaffAccount = {
  email: string;
  fullName: string;
  initialPassword: string;
  role: StaffRole;
};

export type StaffAccountChange =
  | { type: "role"; role: StaffRole }
  | { type: "status"; isEnabled: boolean };
