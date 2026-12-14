"use client";

import { useEffect, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { canOpenStaffPage, isStaffPath, staffChangePasswordUrl, staffLoginUrl } from "@/lib/staffSession";
import { StaffSessionLoading } from "./StaffAuthCard";
import { useStaffSession } from "./useStaffSession";

export function StaffGate({ children }: { children: ReactNode }) {
  const { status, user } = useStaffSession();
  const pathname = usePathname();
  const router = useRouter();
  const allowed = canOpenStaffPage(pathname, user);

  useEffect(() => {
    const { pathname, search, hash } = window.location;
    if (!isStaffPath(pathname)) return;
    const destination = pathname + search + hash;
    if (status === "unauthenticated") router.replace(staffLoginUrl(destination));
    if (status === "authenticated" && user?.mustChangePassword) {
      router.replace(staffChangePasswordUrl(destination));
    } else if (status === "authenticated" && !allowed) {
      router.replace("/forbidden");
    }
  }, [status, pathname, user, allowed, router]);

  return status === "authenticated" && allowed ? children : <StaffSessionLoading />;
}
