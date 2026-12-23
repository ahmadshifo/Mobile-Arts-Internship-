
"use client";

import { useState } from "react";
import Link from "next/link";

const links = [
  { name: "Home", href: "/" },
  { name: "About", href: "/about" },
  { name: "Services", href: "/services" },
  { name: "History", href: "/history" },
  { name: "Contact", href: "/contact" },
] as const;

export default function Navbar() {
  const [menuOpen, setMenuOpen] = useState(false);

  return (
    <header className="mx-auto max-w-6xl px-6 py-6">

      <div className="flex items-center justify-between">
        <Link
          href="/"
          className="text-2xl font-bold text-violet-400"
        >
          MobileArt Training
        </Link>

        {/* Desktop menu */}
        <nav className="hidden gap-8 md:flex">
          {links.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              className="hover:text-violet-400"
            >
              {link.name}
            </Link>
            
          ))}
          <Link href="/about">
              About
            </Link>
        </nav>

        {/* Mobile button */}
        <button
          type="button"
          className="text-3xl md:hidden"
          onClick={() => setMenuOpen(!menuOpen)}
          aria-label={menuOpen ? "Close menu" : "Open menu"}
          aria-expanded={menuOpen}
          aria-controls="mobile-navigation"
        >
          {menuOpen ? "\u2715" : "\u2630"}
        </button>
      </div>

      {/* Mobile menu */}
      {menuOpen && (
        <nav
          id="mobile-navigation"
          className="mt-6 flex flex-col gap-4 rounded-lg bg-slate-800 p-6 md:hidden"
        >
          {links.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              onClick={() => setMenuOpen(false)}
            >
              {link.name}
            </Link>
          ))}
        </nav>
      )}

    </header>
  );
}
