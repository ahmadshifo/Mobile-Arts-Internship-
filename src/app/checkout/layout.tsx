import type { Metadata } from "next";
import type { ReactNode } from "react";
import { CheckoutFrame } from "@/components/checkout/CheckoutFrame";
import "./checkout.css";

export const metadata: Metadata = {
  title: "Mobile checkout | MobiBox Lite",
};

export default function CheckoutLayout({ children }: { children: ReactNode }) {
  return <CheckoutFrame>{children}</CheckoutFrame>;
}
