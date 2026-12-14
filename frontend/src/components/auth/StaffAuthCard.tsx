import type { ReactNode } from "react";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";

export function StaffAuthCard({
  title,
  description,
  children,
}: {
  title: string;
  description: string;
  children: ReactNode;
}) {
  return (
    <main className="grid flex-1 place-items-center px-4 py-8">
      <Card className="w-full max-w-md gap-5 [--card-spacing:--spacing(5)] sm:[--card-spacing:--spacing(6)]">
        <CardHeader className="gap-2">
          <CardTitle className="text-2xl font-bold"><h1>{title}</h1></CardTitle>
          <CardDescription>{description}</CardDescription>
        </CardHeader>
        <CardContent>{children}</CardContent>
      </Card>
    </main>
  );
}

export function StaffSessionLoading() {
  return <p role="status" className="m-auto p-6 text-muted-foreground">Checking your staff session…</p>;
}
