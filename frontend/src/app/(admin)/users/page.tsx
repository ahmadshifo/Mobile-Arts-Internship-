"use client";

import { useEffect } from "react";
import PageHeader from "@/components/layout/PageHeader";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { CreateUserDialog } from "@/components/users/CreateUserDialog";
import { UserActions } from "@/components/users/UserActions";
import { useAppDispatch, useAppSelector } from "@/store/hooks";
import { fetchUsers } from "@/store/slices/usersSlice";

const lastLoginFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

function LastLogin({ value }: { value: string | null }) {
  if (value === null) return <span className="text-muted-foreground">Never signed in</span>;
  return <time dateTime={value}>{lastLoginFormat.format(new Date(value))}</time>;
}

export default function UsersPage() {
  const dispatch = useAppDispatch();
  const currentId = useAppSelector((state) => state.auth.user?.id);
  const { accounts, list } = useAppSelector((state) => state.users);
  const loading = list.status === "idle" || list.status === "loading";

  useEffect(() => {
    const request = dispatch(fetchUsers());
    return () => request.abort();
  }, [dispatch]);

  return (
    <>
      <PageHeader title="Users" description="Manage staff accounts and access."
        actions={<CreateUserDialog disabled={loading} />} />
      <main className="space-y-5 px-4 py-7 sm:px-8" aria-busy={loading}>
        {loading ? (
          <div role="status" className="space-y-3">
            <p className="text-sm text-muted-foreground">Loading staff accounts…</p>
            <Skeleton className="h-16 w-full" />
            <Skeleton className="h-16 w-full" />
            <Skeleton className="h-16 w-full" />
          </div>
        ) : list.status === "failed" ? (
          <Card>
            <CardContent className="space-y-3">
              <div role="alert">
                <h2 className="font-semibold text-destructive">Unable to load users</h2>
                <p className="mt-1 text-muted-foreground">{list.error}</p>
              </div>
              <Button onClick={() => void dispatch(fetchUsers())}>Retry</Button>
            </CardContent>
          </Card>
        ) : accounts.length === 0 ? (
          <Card><CardContent className="py-5 text-center text-muted-foreground">No staff accounts found.</CardContent></Card>
        ) : (
          <div className="overflow-hidden rounded-xl border bg-card">
            <Table aria-label="Staff accounts" className="table-fixed md:table-auto">
              <TableHeader className="bg-muted">
                <TableRow>
                  <TableHead className="px-4">Name and email</TableHead>
                  <TableHead className="hidden md:table-cell">Role</TableHead>
                  <TableHead className="hidden md:table-cell">Status</TableHead>
                  <TableHead className="hidden md:table-cell">Last login</TableHead>
                  <TableHead className="w-24 px-4 text-right">Actions</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {accounts.map((account) => {
                  const status = (
                    <Badge variant={account.isEnabled ? "default" : "secondary"}>
                      {account.isEnabled ? "Enabled" : "Disabled"}
                    </Badge>
                  );
                  const pendingPassword = account.isEnabled && account.mustChangePassword;
                  return (
                    <TableRow key={account.id}>
                      <TableCell className="min-w-0 px-4 py-3 whitespace-normal">
                        <p className="font-semibold break-words">{account.fullName}</p>
                        <p className="mt-0.5 text-sm break-all text-muted-foreground">{account.email}</p>
                        <div className="mt-2 space-y-1 md:hidden">
                          <div className="flex flex-wrap items-center gap-2">
                            <Badge variant="outline">{account.role ?? "Unassigned"}</Badge>
                            {status}
                          </div>
                          {pendingPassword && <p className="text-xs text-muted-foreground">Password change required</p>}
                          <dl className="flex flex-wrap gap-x-2 text-xs">
                            <dt className="font-medium">Last login</dt>
                            <dd><LastLogin value={account.lastLoginAt} /></dd>
                          </dl>
                        </div>
                      </TableCell>
                      <TableCell className="hidden md:table-cell">
                        <Badge variant="outline">{account.role ?? "Unassigned"}</Badge>
                      </TableCell>
                      <TableCell className="hidden md:table-cell">
                        {status}
                        {pendingPassword && <p className="mt-1 text-xs text-muted-foreground">Password change required</p>}
                      </TableCell>
                      <TableCell className="hidden md:table-cell"><LastLogin value={account.lastLoginAt} /></TableCell>
                      <TableCell className="px-4 text-right whitespace-normal">
                        {account.id === currentId
                          ? <span className="text-xs text-muted-foreground">Your account</span>
                          : <UserActions account={account} />}
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </div>
        )}
      </main>
    </>
  );
}
