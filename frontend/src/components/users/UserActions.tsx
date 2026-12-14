"use client";

import { useRef, useState, type FormEvent } from "react";
import { Ellipsis } from "lucide-react";
import { DropdownMenu } from "radix-ui";
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { useAppDispatch, useAppSelector } from "@/store/hooks";
import { clearUpdateError, updateUser } from "@/store/slices/usersSlice";
import type { StaffAccount, StaffAccountChange, StaffRole } from "@/types/staff";
import { StaffRoleField } from "./StaffRoleField";

type Confirmation = { type: "role" } | Extract<StaffAccountChange, { type: "status" }>;

const menuItem = "flex cursor-default items-center rounded-md px-3 py-2.5 text-sm outline-none data-highlighted:bg-accent data-highlighted:text-accent-foreground";

export function UserActions({ account }: { account: StaffAccount }) {
  const dispatch = useAppDispatch();
  const request = useAppSelector((state) => state.users.updates[account.id]);
  const [confirmation, setConfirmation] = useState<Confirmation | null>(null);
  const [role, setRole] = useState<StaffRole | "">("");
  const menuButton = useRef<HTMLButtonElement>(null);
  const busy = request?.loading ?? false;
  const editingRole = confirmation?.type === "role";
  const disabling = confirmation?.type === "status" && !confirmation.isEnabled;
  const actionLabel = editingRole ? "Save role" : disabling ? "Disable account" : "Enable account";
  const title = editingRole ? "Change role" : actionLabel;

  function open(next: Confirmation) {
    dispatch(clearUpdateError(account.id));
    setRole(account.role ?? "");
    setConfirmation(next);
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || !confirmation) return;

    let change: StaffAccountChange;
    if (confirmation.type === "role") {
      if (!role || role === account.role) return;
      change = { type: "role", role };
    } else {
      change = confirmation;
    }

    const result = await dispatch(updateUser({ id: account.id, change }));
    if (updateUser.fulfilled.match(result)) setConfirmation(null);
  }

  return (
    <>
      <DropdownMenu.Root>
        <DropdownMenu.Trigger asChild>
          <Button ref={menuButton} type="button" variant="ghost" size="icon" className="size-11"
            disabled={busy} aria-label={`Manage ${account.email}`}>
            <Ellipsis aria-hidden="true" />
          </Button>
        </DropdownMenu.Trigger>
        <DropdownMenu.Portal>
          <DropdownMenu.Content align="end" sideOffset={4} collisionPadding={12}
            className="z-50 min-w-40 rounded-lg border bg-popover p-1 text-popover-foreground shadow-md">
            <DropdownMenu.Item className={menuItem} onSelect={() => open({ type: "role" })}>
              Change role
            </DropdownMenu.Item>
            <DropdownMenu.Item className={menuItem} onSelect={() => open({ type: "status", isEnabled: !account.isEnabled })}>
              {account.isEnabled ? "Disable account" : "Enable account"}
            </DropdownMenu.Item>
          </DropdownMenu.Content>
        </DropdownMenu.Portal>
      </DropdownMenu.Root>

      <AlertDialog open={confirmation !== null} onOpenChange={(next) => {
        if (!next && !busy) setConfirmation(null);
      }}>
        <AlertDialogContent
          className="w-[calc(100%-2rem)]"
          onEscapeKeyDown={(event) => { if (busy) event.preventDefault(); }}
          onCloseAutoFocus={(event) => {
            event.preventDefault();
            menuButton.current?.focus();
          }}
        >
          <AlertDialogHeader>
            <AlertDialogTitle>{title}</AlertDialogTitle>
            <AlertDialogDescription className="break-words">
              {editingRole
                ? <>The new role for <strong>{account.email}</strong> takes effect on their next sign-in or session refresh.</>
                : disabling
                  ? <>Disable sign-in and revoke refresh sessions for <strong>{account.email}</strong>.</>
                  : <>Allow <strong>{account.email}</strong> to sign in again.</>}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <form onSubmit={submit} aria-busy={busy} className="grid gap-4">
            {editingRole && (
              <StaffRoleField id="update-user-role" label="New role" value={role} onChange={setRole} disabled={busy} />
            )}
            {request?.error && <p role="alert" className="text-sm text-destructive">{request.error}</p>}
            <AlertDialogFooter>
              <AlertDialogCancel type="button" disabled={busy} className="h-11">Cancel</AlertDialogCancel>
              <Button type="submit" variant={disabling ? "destructive" : "default"} className="h-11"
                disabled={busy || (editingRole && (!role || role === account.role))}>
                {busy ? "Saving…" : actionLabel}
              </Button>
            </AlertDialogFooter>
          </form>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
