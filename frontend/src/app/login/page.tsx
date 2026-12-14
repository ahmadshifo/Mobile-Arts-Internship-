"use client";

import { Suspense, useEffect, useState, type FormEvent } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { z } from "zod";
import { PasswordField } from "@/components/auth/PasswordField";
import { StaffAuthCard, StaffSessionLoading } from "@/components/auth/StaffAuthCard";
import { useStaffSession } from "@/components/auth/useStaffSession";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { authorizedStaffReturnUrl, safeStaffReturnUrl, staffChangePasswordUrl } from "@/lib/staffSession";
import { useAppDispatch } from "@/store/hooks";
import { login } from "@/store/slices/authSlice";

const loginInput = z.object({
  email: z.string().trim().email("Enter a valid email address.").max(256, "Use an email address with at most 256 characters."),
  password: z.string().min(1, "Enter your password."),
});

export default function LoginPage() {
  return <Suspense fallback={<StaffSessionLoading />}><LoginForm /></Suspense>;
}

function LoginForm() {
  const { status, user, error } = useStaffSession();
  const [fieldErrors, setFieldErrors] = useState<z.inferFlattenedErrors<typeof loginInput>["fieldErrors"]>({});
  const [submitting, setSubmitting] = useState(false);
  const dispatch = useAppDispatch();
  const router = useRouter();
  const returnUrl = safeStaffReturnUrl(useSearchParams().get("returnUrl"));

  useEffect(() => {
    if (status !== "authenticated" || !user) return;
    if (user.mustChangePassword) {
      router.replace(staffChangePasswordUrl(returnUrl));
    } else {
      router.replace(submitting ? authorizedStaffReturnUrl(returnUrl, user) : "/services");
    }
  }, [status, user, returnUrl, router, submitting]);

  async function signIn(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (status !== "unauthenticated" || submitting) return;
    const data = new FormData(event.currentTarget);
    const parsed = loginInput.safeParse({ email: data.get("email"), password: data.get("password") });
    if (!parsed.success) {
      setFieldErrors(parsed.error.flatten().fieldErrors);
      return;
    }
    setFieldErrors({});
    setSubmitting(true);
    if (!await dispatch(login(parsed.data))) setSubmitting(false);
  }

  if (!submitting && status !== "unauthenticated") return <StaffSessionLoading />;

  const emailError = fieldErrors.email?.[0];
  return (
    <StaffAuthCard title="Staff sign in" description="Use your staff email and password.">
      <form method="post" noValidate onSubmit={signIn} aria-busy={submitting}>
        <fieldset disabled={submitting} className="grid min-w-0 gap-4">
          <div className="grid gap-2">
            <Label htmlFor="staff-email">Email</Label>
            <Input
              id="staff-email"
              name="email"
              type="email"
              autoComplete="username"
              required
              aria-invalid={Boolean(emailError)}
              aria-describedby={emailError ? "staff-email-error" : undefined}
              className="h-11"
            />
            {emailError && <p id="staff-email-error" role="alert" className="text-sm text-destructive">{emailError}</p>}
          </div>
          <PasswordField name="password" label="Password" autoComplete="current-password" error={fieldErrors.password?.[0]} />
          {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
          <Button type="submit" className="h-11">{submitting ? "Signing in…" : "Sign in"}</Button>
        </fieldset>
      </form>
      <p className="mt-5 border-t pt-4 text-sm text-muted-foreground">
        Five failed sign-in attempts lock the account for 15 minutes. If an Admin disabled your account, contact an Admin to restore access.
      </p>
    </StaffAuthCard>
  );
}
