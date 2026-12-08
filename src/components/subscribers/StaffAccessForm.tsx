"use client";

import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { saveStaffToken } from "@/lib/api/staffAccess";

export function StaffAccessForm({ onSaved }: { onSaved: () => void }) {
  const [token, setToken] = useState("");

  return (
    <form className="flex max-w-md flex-wrap items-center gap-2" onSubmit={(event) => {
      event.preventDefault();
      if (!token.trim()) return;
      saveStaffToken(token);
      setToken("");
      onSaved();
    }}>
      <Input aria-label="Staff access token" type="password" autoComplete="off" spellCheck={false}
        placeholder="Staff access token" value={token} onChange={(event) => setToken(event.target.value)}
        className="min-w-40 flex-1" />
      <Button type="submit" variant="outline" disabled={!token.trim()}>Connect</Button>
    </form>
  );
}
