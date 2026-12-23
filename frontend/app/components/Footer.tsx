
"use client";

import { useState } from "react";


export default function Footer() {
  const [menuOpen, setMenuOpen] = useState(false);

  return (
      <footer className="border-t border-slate-800 px-6 py-6 text-center text-slate-400">
        © 2026 AhmadDev. All rights reserved.
      </footer>
  );
}
