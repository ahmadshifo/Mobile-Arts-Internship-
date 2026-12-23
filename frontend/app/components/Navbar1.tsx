
"use client";

import { useState } from "react";


export default function Navbar() {
  const [menuOpen, setMenuOpen] = useState(false);

  return (
    <header className="mx-auto max-w-6xl px-6 py-6">

      <div className="flex items-center justify-between">

        <h1 className="text-2xl font-bold text-violet-400">
          MobileArt Training
        </h1>

        {/* Desktop navigation */}
        <nav className="hidden gap-8 md:flex">
          <a href="#home">Home</a>
          <a href="#features">Features</a>
          <a href="#about">About</a>
          <a href="#contact">Contact</a>
        </nav>

        {/* Mobile menu button */}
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

      {/* Mobile navigation */}
      {menuOpen && (
        <nav
          id="mobile-navigation"
          className="mt-6 flex flex-col gap-4 rounded-lg bg-violet-800 p-6 md:hidden"
        >
          <a href="#home" onClick={() => setMenuOpen(false)}>
            Home
          </a>

          <a href="#features" onClick={() => setMenuOpen(false)}>
            Features
          </a>

          <a href="#about" onClick={() => setMenuOpen(false)}>
            About
          </a>

          <a href="#contact" onClick={() => setMenuOpen(false)}>
            Contact
          </a>
        </nav>
      )}

    </header>
  );
}
