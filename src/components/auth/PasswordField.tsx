"use client";

import { useState } from "react";
import { Eye, EyeOff } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

export function PasswordField({ name, label, autoComplete, error, hintId }: {
  name: string;
  label: string;
  autoComplete: "current-password" | "new-password";
  error?: string;
  hintId?: string;
}) {
  const [visible, setVisible] = useState(false);
  const description = [hintId, error ? name + "-error" : undefined].filter(Boolean).join(" ");
  const Icon = visible ? EyeOff : Eye;

  return (
    <div className="grid gap-2">
      <Label htmlFor={name}>{label}</Label>
      <div className="relative">
        <Input
          id={name}
          name={name}
          type={visible ? "text" : "password"}
          autoComplete={autoComplete}
          required
          aria-invalid={Boolean(error)}
          aria-describedby={description || undefined}
          className="h-11 pr-12"
        />
        <Button
          type="button"
          variant="ghost"
          className="absolute inset-y-0 right-0 size-11"
          aria-label={(visible ? "Hide " : "Show ") + label.toLowerCase()}
          aria-controls={name}
          onClick={() => setVisible(!visible)}
        >
          <Icon aria-hidden="true" />
        </Button>
      </div>
      {error && <p id={name + "-error"} role="alert" className="text-sm text-destructive">{error}</p>}
    </div>
  );
}
