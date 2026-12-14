import { z } from "zod";
import { staffRoles, type CreateStaffAccount, type StaffAccount, type StaffAccountChange } from "@/types/staff";
import { readStaffJson, type StaffRequest } from "./staffClient";

const account = z.object({
  id: z.string().uuid(),
  email: z.string(),
  fullName: z.string(),
  role: z.enum(staffRoles).nullable(),
  isEnabled: z.boolean(),
  mustChangePassword: z.boolean(),
  lastLoginAt: z.string().datetime({ offset: true }).nullable(),
});

async function readAccount(response: Response): Promise<StaffAccount> {
  const result = account.safeParse(await readStaffJson<unknown>(response));
  if (!result.success) throw new Error("The API returned an invalid staff account.");
  return result.data;
}

export function getUsers(request: StaffRequest, signal?: AbortSignal): Promise<StaffAccount[]> {
  return request("users", async (response) => {
    const result = account.array().safeParse(await readStaffJson<unknown>(response));
    if (!result.success) throw new Error("The API returned an invalid staff list.");
    return result.data;
  }, { signal });
}

export function postUser(request: StaffRequest, input: CreateStaffAccount): Promise<StaffAccount> {
  return request("users", readAccount, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(input),
  });
}

export function changeUser(request: StaffRequest, id: string, change: StaffAccountChange): Promise<StaffAccount> {
  const { type, ...body } = change;
  return request(`users/${id}/${type}`, readAccount, {
    method: type === "role" ? "PUT" : "PATCH",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}
