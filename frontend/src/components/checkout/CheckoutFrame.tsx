"use client";

import { createContext, useContext, useEffect, useState, type ReactNode } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { Check, Gamepad2, LockKeyhole } from "lucide-react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import {
  checkoutErrorMessage, checkoutRoutes, formatCheckoutPrice, getCheckoutOffer, getCheckoutReceipt,
  getCheckoutSession, type CheckoutOffer, type CheckoutReceipt, type PendingCheckout,
} from "@/lib/api/checkout";
import { CheckoutNote } from "./CheckoutNote";
import { CheckoutSteps } from "./CheckoutSteps";

type Stage =
  | { kind: "offer"; data: CheckoutOffer }
  | { kind: "pending"; data: PendingCheckout }
  | { kind: "receipt"; data: CheckoutReceipt };
type StageResult = Stage | { kind: "missing" } | { kind: "error"; message: string };

const CheckoutContext = createContext<{ stage: Stage; refresh: () => void } | null>(null);

export function useCheckout() {
  const checkout = useContext(CheckoutContext);
  if (!checkout) throw new Error("Checkout content requires a loaded checkout.");
  return checkout;
}

async function loadStage(path: string, signal: AbortSignal): Promise<StageResult> {
  const session = await getCheckoutSession(signal);
  if (session?.status === "Subscribed") return { kind: "receipt", data: await getCheckoutReceipt(signal) };
  if (session) return { kind: "pending", data: session };
  if (path === checkoutRoutes.mobile) return { kind: "offer", data: await getCheckoutOffer(signal) };
  return { kind: "missing" };
}

export function CheckoutFrame({ children }: { children: ReactNode }) {
  const path = usePathname();
  const router = useRouter();
  const [revision, setRevision] = useState(0);
  const [loaded, setLoaded] = useState<{ key: string; result: StageResult }>();
  const key = `${path}:${revision}`;
  const refresh = () => setRevision((value) => value + 1);

  useEffect(() => {
    const controller = new AbortController();
    void loadStage(path, controller.signal).then(
      (result) => { if (!controller.signal.aborted) setLoaded({ key, result }); },
      (error: unknown) => {
        if (!controller.signal.aborted)
          setLoaded({ key, result: { kind: "error", message: checkoutErrorMessage(error) } });
      },
    );
    return () => controller.abort();
  }, [path, key]);

  useEffect(() => {
    function onPageShow(event: PageTransitionEvent) {
      if (event.persisted) setRevision((value) => value + 1);
    }
    window.addEventListener("pageshow", onPageShow);
    return () => window.removeEventListener("pageshow", onPageShow);
  }, []);

  const result = loaded?.key === key ? loaded.result : null;
  const stage = result && "data" in result ? result : null;
  const destination = stage?.kind === "pending" ? checkoutRoutes.verify
    : stage?.kind === "receipt" ? checkoutRoutes.receipt : checkoutRoutes.mobile;
  const moving = Boolean(stage && path !== destination);
  useEffect(() => {
    if (moving) router.replace(destination);
  }, [destination, moving, router]);

  const terms = stage?.data;
  const price = terms ? formatCheckoutPrice(terms) : null;
  const offer = stage?.kind === "offer" ? stage.data : null;
  const receipt = stage?.kind === "receipt" ? stage.data : null;
  const carrierNames = offer?.billingOptions.map((carrier) => carrier.name) ?? [];
  const step = path === checkoutRoutes.verify ? 2 : path === checkoutRoutes.receipt ? 3 : 1;

  return (
    <div className="co-root">
      <header className="co-bar">
        <div className="co-bar-inner">
          <div className="co-brand">
            <span className="co-game"><Gamepad2 size={20} aria-hidden /></span>
            {terms?.serviceName ?? "MobiBox Lite"}
          </div>
          <div className="co-secure">
            <LockKeyhole size={14} aria-hidden />
            <span>Secure checkout · powered by <strong>MobiBox Lite</strong></span>
          </div>
        </div>
      </header>

      <main className="co-main">
        <section aria-label="About the service" className="co-offer">
          <div className="co-intro">
            {terms && terms.trialDays > 0 && <span className="co-trial">{terms.trialDays}-day free trial</span>}
            <h1>{terms?.serviceName ?? "Mobile checkout"}</h1>
            {offer?.description && <p>{offer.description}</p>}
          </div>
          {terms && (
            <ul>
              <li><span><Check size={14} strokeWidth={3} aria-hidden /></span>Pay with your mobile bill or prepaid balance</li>
              {receipt?.cancellation && (
                <li><span><Check size={14} strokeWidth={3} aria-hidden /></span>Cancel by sending an SMS to your operator</li>
              )}
            </ul>
          )}
          {terms && price && (
            <div className="co-price">
              <span>{terms.trialDays > 0 ? "After the free trial" : "Subscription price"}</span>
              <span><strong>{price.amount}</strong> / {price.period}</span>
            </div>
          )}
        </section>

        <section aria-label="Checkout" className="min-w-0">
          <Card className="co-card">
            {stage && !moving ? (
              <CheckoutContext.Provider key={key} value={{ stage, refresh }}>{children}</CheckoutContext.Provider>
            ) : (
              <>
                <CheckoutSteps step={step} />
                {result?.kind === "error" ? (
                  <>
                    <div role="alert">
                      <h2>Couldn’t load checkout</h2>
                      <p className="co-description">{result.message}</p>
                    </div>
                    <Button type="button" className="co-primary" onClick={refresh}>Retry</Button>
                  </>
                ) : result?.kind === "missing" ? (
                  <>
                    <div>
                      <h2>{step === 3 ? "Receipt unavailable" : "Checkout session unavailable"}</h2>
                      <p className="co-description">Start a checkout to verify your mobile number and view your receipt.</p>
                    </div>
                    <Button asChild className="co-primary"><Link href={checkoutRoutes.mobile}>Start checkout</Link></Button>
                  </>
                ) : <p className="co-description" role="status">Loading checkout…</p>}
              </>
            )}
          </Card>
        </section>
      </main>

      <footer className="co-footer">
        <div className="co-bar-inner">
          <p>{carrierNames.length
            ? `Charges appear on your ${new Intl.ListFormat("en", { type: "disjunction" }).format(carrierNames)} bill.`
            : "Charges appear on your mobile account."}</p>
          <nav aria-label="Checkout footer">
            <CheckoutNote kind="Terms" terms={terms} />
            <CheckoutNote kind="Privacy" />
            <Link href="/services">Back to admin</Link>
          </nav>
        </div>
      </footer>
    </div>
  );
}
