"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Box, ChevronDown, KeyRound, Layers, LogOut, Monitor, UserRoundCog, Users } from "lucide-react";
import { DropdownMenu } from "radix-ui";
import { usePermission } from "@/components/auth/usePermission";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { staffChangePasswordUrl } from "@/lib/staffSession";
import { useAppDispatch, useAppSelector } from "@/store/hooks";
import { logout } from "@/store/slices/authSlice";

const accountMenuItem = "flex cursor-default items-center gap-2 rounded-md px-3 py-2.5 text-sm outline-none data-highlighted:bg-accent data-highlighted:text-accent-foreground";

export default function Sidebar() {
  const pathname = usePathname();
  const user = useAppSelector((state) => state.auth.user);
  const canManageUsers = usePermission("CanManageUsers");
  const dispatch = useAppDispatch();

  return (
    <aside
      aria-label="Sidebar"
      className="flex shrink-0 flex-col gap-7 bg-sidebar px-4 py-5 text-sidebar-foreground lg:w-[232px]"
    >
      <Link
        href="/services"
        className="flex items-center gap-2.5 rounded-lg px-2 py-1 focus-visible:outline-2 focus-visible:outline-sidebar-ring"
      >
        <span className="flex size-9 items-center justify-center rounded-[10px] bg-primary text-white">
          <Box className="size-5" aria-hidden="true" />
        </span>

        <span className="font-heading text-xl font-bold text-white">
          MobiBox <span className="text-teal-300">Lite</span>
        </span>
      </Link>

      <nav aria-label="Main navigation" className="flex flex-col gap-1">
        {[
            { href: "/services", label: "Services", icon: Layers },
            { href: "/subscribers", label: "Subscribers", icon: Users },
            ...(canManageUsers ? [{ href: "/users", label: "Users", icon: UserRoundCog }] : []),
        ].map(({ href, label, icon: Icon }) => {
            const exact = pathname === href;
            const active = exact || pathname.startsWith(href + "/");

            return (
                <Button
                    key={href}
                    asChild
                    variant="ghost"
                    className={`h-11 justify-start gap-3 rounded-[10px] px-3 text-[15px] hover:bg-slate-700 hover:text-white ${
                        active
                            ? "bg-sidebar-accent font-semibold text-white"
                            : "text-sidebar-foreground"
                }`}
                >
                    <Link
                        href={href}
                        aria-current={exact ? "page" : active ? "location" : undefined}
                    >
                        <Icon
                            className={`size-[18px] ${active ? "text-teal-300" : ""}`}
                            aria-hidden="true"
                        />
                        {label}
                    </Link>
                    </Button>
                );
        })}

        <Button
          asChild
          variant="ghost"
          className="h-11 justify-start gap-3 px-3 text-[15px] hover:bg-slate-700 hover:text-white"
        >
          <Link href="/checkout/mobile-number">
            <Monitor className="size-[18px]" aria-hidden="true" />
            Checkout
          </Link>
        </Button>
      </nav>

      {user && (
        <div className="lg:mt-auto">
          <DropdownMenu.Root>
            <DropdownMenu.Trigger asChild>
              <Button
                type="button"
                variant="ghost"
                aria-label={`${user.fullName}, ${user.role}, account menu`}
                className="h-auto w-full justify-between gap-2 rounded-xl bg-sidebar-accent p-3 text-left hover:bg-slate-700 hover:text-white aria-expanded:bg-slate-700 aria-expanded:text-white"
              >
                <span className="min-w-0">
                  <span className="block truncate text-[13px] font-semibold text-white">{user.fullName}</span>
                  <Badge variant="secondary" className="mt-1">{user.role}</Badge>
                </span>
                <ChevronDown aria-hidden="true" />
              </Button>
            </DropdownMenu.Trigger>
            <DropdownMenu.Portal>
              <DropdownMenu.Content
                sideOffset={6}
                collisionPadding={12}
                align="end"
                className="z-50 min-w-48 rounded-lg border bg-popover p-1 text-popover-foreground shadow-md"
              >
                <DropdownMenu.Item asChild className={accountMenuItem}>
                  <Link href={staffChangePasswordUrl(pathname)}>
                    <KeyRound className="size-4" aria-hidden="true" />
                    Change password
                  </Link>
                </DropdownMenu.Item>
                <DropdownMenu.Item className={accountMenuItem} onSelect={() => void dispatch(logout())}>
                  <LogOut className="size-4" aria-hidden="true" />
                  Log out
                </DropdownMenu.Item>
              </DropdownMenu.Content>
            </DropdownMenu.Portal>
          </DropdownMenu.Root>
        </div>
      )}
    </aside>
  );
}
