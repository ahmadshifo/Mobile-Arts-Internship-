import { z } from "zod";

export const staffPassword = z.string()
  .min(8, "Use at least 8 characters.")
  .regex(/[A-Z]/, "Add an uppercase letter.")
  .regex(/[a-z]/, "Add a lowercase letter.")
  .regex(/[0-9]/, "Add a number.");

export const staffPasswordHint = "Use at least 8 characters with an uppercase letter, a lowercase letter, and a number.";
