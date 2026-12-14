"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";

import { useCheckout } from "@/components/checkout/CheckoutFrame";
import { CheckoutSteps } from "@/components/checkout/CheckoutSteps";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  CheckoutApiError, checkoutErrorMessage, checkoutRoutes, resendCheckoutCode, resetCheckout, verifyCheckoutCode,
  type PendingCheckout,
} from "@/lib/api/checkout";

function observeChallenge(challenge: PendingCheckout, now: number) {
  const serverTime = Date.parse(challenge.serverTime);
  return {
    ...challenge,
    localExpiry: now + Date.parse(challenge.expiresAt) - serverTime,
    localResend: now + Date.parse(challenge.resendAvailableAt) - serverTime,
  };
}

export default function VerifyCodePage() {
  const { stage, refresh } = useCheckout();
  return stage.kind === "pending" ? <VerificationForm pending={stage.data} refresh={refresh} /> : null;
}

function VerificationForm({ pending, refresh }: { pending: PendingCheckout; refresh: () => void }) {
  const router = useRouter();
  const [challenge, setChallenge] = useState(() => observeChallenge(pending, Date.now()));
  const [now, setNow] = useState(Date.now);
  const [code, setCode] = useState("");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [needsRestart, setNeedsRestart] = useState(false);
  const [action, setAction] = useState<"verify" | "resend" | "reset" | null>(null);
  const intent = useRef<{ code: string; key: string } | null>(null);

  const locked = challenge.status === "Locked" || challenge.attemptsRemaining === 0;
  const expired = now >= challenge.localExpiry;
  const seconds = Math.max(0, Math.ceil((challenge.localResend - now) / 1000));

  useEffect(() => {
    const interval = window.setInterval(() => setNow(Date.now()), 250);
    return () => window.clearInterval(interval);
  }, []);

  function handleError(error: unknown) {
    if (error instanceof CheckoutApiError) {
      if (error.code === "code_used" || error.code === "checkout_not_found") {
        refresh();
        return;
      }
      const receivedAt = Date.now();
      setNow(receivedAt);
      setChallenge((value) => ({
        ...value,
        attemptsRemaining: error.attemptsRemaining ?? value.attemptsRemaining,
        localExpiry: error.code === "code_expired" ? receivedAt : value.localExpiry,
        localResend: error.retryAfter && error.code === "send_cooldown"
          ? receivedAt + error.retryAfter * 1000 : value.localResend,
        canResend: value.canResend && error.code !== "send_limit",
      }));
      if (error.code === "offer_changed" || error.code === "offer_unavailable")
        setNeedsRestart(true);
      if (error.status < 500) intent.current = null;
    }
    setError(checkoutErrorMessage(error));
  }

  async function confirmCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (action || locked || expired || needsRestart) return;
    if (code.length !== challenge.codeLength) {
      setError(`Enter the ${challenge.codeLength}-digit code.`);
      return;
    }

    const key = intent.current?.code === code ? intent.current.key : crypto.randomUUID();
    intent.current = { code, key };
    setAction("verify");
    setError("");
    setNotice("");
    try {
      const result = await verifyCheckoutCode(code, key);
      if (result.status === "Subscribed") {
        router.replace(checkoutRoutes.receipt);
        return;
      }
    } catch (error) {
      handleError(error);
    }
    setAction(null);
  }

  async function resend() {
    if (action || locked || seconds || !challenge.canResend || needsRestart) return;
    setAction("resend");
    setError("");
    setNotice("");
    try {
      const next = await resendCheckoutCode();
      const receivedAt = Date.now();
      setChallenge(observeChallenge(next, receivedAt));
      setNow(receivedAt);
      setCode("");
      intent.current = null;
      setNotice("A new code was sent. Use the most recent SMS.");
    } catch (error) {
      handleError(error);
    } finally {
      setAction(null);
    }
  }

  async function restart() {
    if (action) return;
    setAction("reset");
    setError("");
    try {
      await resetCheckout();
      router.replace(checkoutRoutes.mobile);
    } catch (error) {
      setError(checkoutErrorMessage(error));
      setAction(null);
    }
  }

  return (
    <>
      <CheckoutSteps step={2} />
      <div>
        <h2>Enter the verification code</h2>
        <p className="co-description">
          We sent a {challenge.codeLength}-digit code to <strong>{challenge.maskedPhoneNumber}</strong>.{" "}
          <button type="button" className="co-link" onClick={restart} disabled={action !== null}>
            {action === "reset" ? "Starting over…" : "Change number"}
          </button>
        </p>
      </div>

      {locked ? (
        <div className="co-blocked" role="alert">
          <strong>Too many wrong codes</strong>
          <p>For your security this attempt was blocked. Start again to verify your number.</p>
          <button type="button" className="co-link justify-self-start" onClick={restart} disabled={action !== null}>
            Start again
          </button>
          {error && <p className="co-error">{error}</p>}
        </div>
      ) : (
        <form className="co-code-form" onSubmit={confirmCode}>
          <div>
            <label className="co-label" htmlFor="checkout-code">Verification code</label>
            <Input
              id="checkout-code"
              className="co-input co-code"
              inputMode="numeric"
              autoComplete="one-time-code"
              value={code}
              maxLength={challenge.codeLength}
              placeholder={"•".repeat(challenge.codeLength)}
              readOnly={action !== null}
              aria-invalid={Boolean(error)}
              aria-describedby="checkout-code-hint checkout-code-error"
              onChange={(event) => {
                setCode(event.target.value.replace(/\D/g, "").slice(0, challenge.codeLength));
                if (!needsRestart) setError("");
              }}
            />
            <p className="co-help" id="checkout-code-hint">
              {challenge.attemptsRemaining} {challenge.attemptsRemaining === 1 ? "attempt" : "attempts"} left.
            </p>
            <p className="co-error" id="checkout-code-error" aria-live="polite">
              {error || (expired ? "This code expired. Request a new code or start again." : "")}
            </p>
          </div>

          <Button type="submit" className="co-primary" disabled={action !== null || expired || needsRestart}>
            {action === "verify" ? "Verifying…" : "Confirm and subscribe"}
          </Button>
          <Button type="button" variant="ghost" className="co-resend" onClick={resend}
            disabled={action !== null || seconds > 0 || !challenge.canResend || needsRestart}>
            {action === "resend" ? "Sending code…" : seconds > 0 && challenge.canResend
              ? `Resend code in ${seconds}s` : "Resend code"}
          </Button>
          {!challenge.canResend && <p className="co-fine">Send limit reached. Use your last code or start again.</p>}
          {notice && !expired && <p className="co-fine" role="status">{notice}</p>}
        </form>
      )}
    </>
  );
}
