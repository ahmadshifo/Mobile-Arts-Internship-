"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState, type FormEvent } from "react";
import { toast } from "sonner";
import { z } from "zod";
import { PasswordField } from "@/components/auth/PasswordField";
import { StaffAuthCard, StaffSessionLoading } from "@/components/auth/StaffAuthCard";
import { useStaffSession } from "@/components/auth/useStaffSession";
import { Button } from "@/components/ui/button";
import { authorizedStaffReturnUrl, safeStaffReturnUrl, staffLoginUrl } from "@/lib/staffSession";
import { staffPassword, staffPasswordHint } from "@/lib/validation/staffPassword";
import { useAppDispatch } from "@/store/hooks";
import { changePassword, logout } from "@/store/slices/authSlice";

const passwordInput = z.object({
  currentPassword: z.string().min(1, "Enter your current password."),
  newPassword: staffPassword,
  confirmPassword: z.string().min(1, "Confirm your new password."),
}).refine((values) => values.currentPassword !== values.newPassword || !values.newPassword, {
  path: ["newPassword"],
  message: "Choose a password different from the current password.",
}).refine((values) => values.confirmPassword === values.newPassword || !values.confirmPassword, {
  path: ["confirmPassword"],
  message: "The new passwords must match.",
});

export default function ChangePasswordPage() {
  return <Suspense fallback={<StaffSessionLoading />}><ChangePasswordForm /></Suspense>;
}

function ChangePasswordForm() {
  const { status, user } = useStaffSession();
  const [fieldErrors, setFieldErrors] = useState<z.inferFlattenedErrors<typeof passwordInput>["fieldErrors"]>({});
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const dispatch = useAppDispatch();
  const router = useRouter();
  const returnUrl = safeStaffReturnUrl(useSearchParams().get("returnUrl"));

  useEffect(() => {
    if (status === "unauthenticated") router.replace(staffLoginUrl(returnUrl));
  }, [status, returnUrl, router]);

  async function savePassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (submitting || status !== "authenticated") return;
    setError(null);
    const data = new FormData(event.currentTarget);
    const result = passwordInput.safeParse(Object.fromEntries(data));
    if (!result.success) {
      setFieldErrors(result.error.flatten().fieldErrors);
      return;
    }
    setFieldErrors({});
    setSubmitting(true);
    try {
      const { currentPassword, newPassword } = result.data;
      if (await dispatch(changePassword({ currentPassword, newPassword }))) {
        toast.success("Password changed. Sign in with your new password.");
      }
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "Unable to change the password. Try again.");
    } finally {
      setSubmitting(false);
    }
  }

  if (status !== "authenticated" || !user) return <StaffSessionLoading />;

  const required = user.mustChangePassword;
  return (
    <StaffAuthCard
      title={required ? "Password change required" : "Change password"}
      description={required
        ? "Change your initial password before using the staff tools. You’ll then sign in with the new password."
        : "Set a new password for your staff account. You’ll be signed out after saving it."}
    >
      <form method="post" noValidate onSubmit={savePassword} aria-busy={submitting}>
        <fieldset disabled={submitting} className="grid min-w-0 gap-4">
          <PasswordField
            name="currentPassword"
            label="Current password"
            autoComplete="current-password"
            error={fieldErrors.currentPassword?.[0]}
          />
          <div className="grid gap-2">
            <PasswordField
              name="newPassword"
              label="New password"
              autoComplete="new-password"
              hintId="password-policy"
              error={fieldErrors.newPassword?.[0]}
            />
            <p id="password-policy" className="text-sm text-muted-foreground">
              {staffPasswordHint}
            </p>
          </div>
          <PasswordField
            name="confirmPassword"
            label="Confirm new password"
            autoComplete="new-password"
            error={fieldErrors.confirmPassword?.[0]}
          />
          {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
          <Button type="submit" className="h-11">{submitting ? "Saving password…" : "Change password"}</Button>
        </fieldset>
      </form>
      {required ? (
        <Button type="button" variant="outline" disabled={submitting} className="mt-3 h-11 w-full"
          onClick={() => void dispatch(logout())}>
          Log out
        </Button>
      ) : (
        <Button variant="outline" asChild className="mt-3 h-11 w-full">
          <Link href={authorizedStaffReturnUrl(returnUrl, user)}>Cancel</Link>
        </Button>
      )}
    </StaffAuthCard>
  );
}
