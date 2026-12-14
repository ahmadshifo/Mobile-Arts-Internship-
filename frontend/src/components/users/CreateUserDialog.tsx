"use client";

import { useRef, useState, type FormEvent } from "react";
import { Plus } from "lucide-react";
import { Dialog } from "radix-ui";
import { z } from "zod";
import { PasswordField } from "@/components/auth/PasswordField";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { staffPassword, staffPasswordHint } from "@/lib/validation/staffPassword";
import { useAppDispatch, useAppSelector } from "@/store/hooks";
import { clearCreateError, createUser } from "@/store/slices/usersSlice";
import { staffRoles, type StaffRole } from "@/types/staff";
import { StaffRoleField } from "./StaffRoleField";

const createInput = z.object({
  fullName: z.string().trim().min(1, "Enter the full name.").max(160, "Use at most 160 characters."),
  email: z.string().trim().email("Enter a valid email address.").max(256, "Use at most 256 characters."),
  initialPassword: staffPassword,
  role: z.enum(staffRoles, { errorMap: () => ({ message: "Choose a role." }) }),
});

const inputFields = [
  { name: "fullName", label: "Full name", type: "text" },
  { name: "email", label: "Email", type: "email" },
] as const;

export function CreateUserDialog({ disabled }: { disabled: boolean }) {
  const dispatch = useAppDispatch();
  const request = useAppSelector((state) => state.users.create);
  const [open, setOpen] = useState(false);
  const [role, setRole] = useState<StaffRole | "">("");
  const [issues, setIssues] = useState<z.inferFlattenedErrors<typeof createInput>["fieldErrors"]>({});
  const formRef = useRef<HTMLFormElement>(null);

  function close() {
    formRef.current?.reset();
    setIssues({});
    setRole("");
    setOpen(false);
  }

  function changeOpen(next: boolean) {
    if (request.loading) return;
    dispatch(clearCreateError());
    if (next) setOpen(true);
    else close();
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (request.loading || disabled) return;
    dispatch(clearCreateError());
    const data = Object.fromEntries(new FormData(event.currentTarget));
    const parsed = createInput.safeParse({ ...data, role });
    if (!parsed.success) {
      setIssues(parsed.error.flatten().fieldErrors);
      return;
    }
    setIssues({});
    if (await dispatch(createUser(parsed.data))) close();
  }

  return (
    <Dialog.Root open={open} onOpenChange={changeOpen}>
      <Dialog.Trigger asChild>
        <Button type="button" disabled={disabled || request.loading} className="h-11 gap-2 px-4">
          <Plus aria-hidden="true" />
          Create user
        </Button>
      </Dialog.Trigger>
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-50 bg-black/40" />
        <Dialog.Content className="fixed top-1/2 left-1/2 z-50 grid max-h-[calc(100dvh-2rem)] w-[calc(100%-2rem)] max-w-md -translate-x-1/2 -translate-y-1/2 gap-4 overflow-y-auto rounded-xl bg-popover p-5 text-popover-foreground shadow-lg outline-none sm:p-6">
          <div className="space-y-1.5">
            <Dialog.Title className="font-heading text-xl font-semibold">Create user</Dialog.Title>
            <Dialog.Description className="text-sm text-muted-foreground">
              New staff must change their initial password before they can use the staff tools.
            </Dialog.Description>
          </div>
          <form ref={formRef} method="post" noValidate onSubmit={submit} aria-busy={request.loading}>
            <fieldset disabled={request.loading} className="grid min-w-0 gap-4">
              {inputFields.map(({ name, label, type }) => {
                const message = issues[name]?.[0];
                return (
                  <div key={name} className="grid gap-2">
                    <Label htmlFor={`create-user-${name}`}>{label}</Label>
                    <Input
                      id={`create-user-${name}`}
                      name={name}
                      type={type}
                      autoComplete="off"
                      required
                      aria-invalid={Boolean(message)}
                      aria-describedby={message ? `create-user-${name}-error` : undefined}
                      className="h-11"
                    />
                    {message && <p id={`create-user-${name}-error`} role="alert" className="text-sm text-destructive">{message}</p>}
                  </div>
                );
              })}
              <StaffRoleField id="create-user-role" label="Role" value={role} onChange={setRole}
                disabled={request.loading} error={issues.role?.[0]} />
              <div className="grid gap-2">
                <PasswordField name="initialPassword" label="Initial password" autoComplete="new-password"
                  hintId="initial-password-hint" error={issues.initialPassword?.[0]} />
                <p id="initial-password-hint" className="text-sm text-muted-foreground">{staffPasswordHint}</p>
              </div>
              {request.error && <p role="alert" className="text-sm text-destructive">{request.error}</p>}
              <div className="flex flex-wrap justify-end gap-2">
                <Dialog.Close asChild><Button type="button" variant="outline" className="h-11">Cancel</Button></Dialog.Close>
                <Button type="submit" disabled={disabled} className="h-11">
                  {request.loading ? "Creating…" : "Create user"}
                </Button>
              </div>
            </fieldset>
          </form>
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
