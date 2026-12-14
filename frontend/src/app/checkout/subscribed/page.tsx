"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { Check } from "lucide-react";

import { useCheckout } from "@/components/checkout/CheckoutFrame";
import { CheckoutSteps } from "@/components/checkout/CheckoutSteps";
import { Button } from "@/components/ui/button";
import {
  checkoutErrorMessage, checkoutRoutes, formatCheckoutPrice, resetCheckout, type CheckoutReceipt,
} from "@/lib/api/checkout";

const trialDate = new Intl.DateTimeFormat("en-GB", {
  day: "2-digit", month: "short", year: "numeric", timeZone: "UTC",
});

export default function SubscribedPage() {
  const { stage } = useCheckout();
  return stage.kind === "receipt" ? <ReceiptView receipt={stage.data} /> : null;
}

function ReceiptView({ receipt }: { receipt: CheckoutReceipt }) {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const price = formatCheckoutPrice(receipt);

  async function startAgain() {
    setBusy(true);
    setError("");
    try {
      await resetCheckout();
      router.replace(checkoutRoutes.mobile);
    } catch (error) {
      setError(checkoutErrorMessage(error));
      setBusy(false);
    }
  }

  const rows = [
    { label: "Service", value: receipt.serviceName },
    { label: "Mobile number", value: receipt.maskedPhoneNumber },
    ...(receipt.trialEndsAt ? [{
      label: "Free trial ends",
      value: <time dateTime={receipt.trialEndsAt}>{trialDate.format(new Date(receipt.trialEndsAt))}</time>,
    }] : []),
    { label: receipt.trialEndsAt ? "Then" : "Price", value: `${price.amount} / ${price.period}` },
    { label: "Subscription ID", value: receipt.subscriptionCode },
  ];

  return (
    <>
      <CheckoutSteps step={3} />
      <div className="co-success">
        <span className="co-done"><Check size={34} strokeWidth={2.5} aria-hidden /></span>
        <h2>You’re subscribed!</h2>
        {receipt.welcomeSmsStatus === "Sent" && <p className="co-description">We sent the details by SMS.</p>}
      </div>

      <dl className="co-receipt">
        {rows.map(({ label, value }) => (
          <div key={label}><dt>{label}</dt><dd>{value}</dd></div>
        ))}
      </dl>

      <Button className="co-primary" type="button" onClick={startAgain} disabled={busy}>
        {busy ? "Starting over…" : "Start another checkout"}
      </Button>
      {error && <p className="co-error" role="alert">{error}</p>}
      {receipt.cancellation && (
        <p className="co-fine">
          To cancel, send <strong>{receipt.cancellation.keyword}</strong> to <strong>{receipt.cancellation.shortcode}</strong>.
        </p>
      )}
    </>
  );
}
