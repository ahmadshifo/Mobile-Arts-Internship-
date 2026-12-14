import { dotnetApiUrl } from "./urls";

export const checkoutRoutes = {
  mobile: "/checkout/mobile-number",
  verify: "/checkout/verify-code",
  receipt: "/checkout/subscribed",
} as const;

type CheckoutPrice = {
  price: number;
  currency: string;
  cycle: "Daily" | "Weekly" | "Monthly";
};

type CheckoutTerms = CheckoutPrice & { serviceName: string; trialDays: number };
type CancellationCommand = { keyword: string; shortcode: string };

export type CheckoutOffer = CheckoutTerms & {
  serviceId: number;
  description: string | null;
  billingOptions: {
    operatorId: number;
    name: string;
    countryCode: string;
    countryName: string;
    dialCode: string;
  }[];
  offerVersion: string;
  termsVersion: string;
};

export type PendingCheckout = CheckoutTerms & {
  status: "PendingOtp" | "Locked";
  maskedPhoneNumber: string;
  codeLength: number;
  attemptsRemaining: number;
  expiresAt: string;
  resendAvailableAt: string;
  serverTime: string;
  canResend: boolean;
};

type VerifiedCheckout = { status: "Subscribed"; receiptUrl: string };

export type CheckoutReceipt = CheckoutTerms & {
  subscriptionCode: string;
  maskedPhoneNumber: string;
  trialEndsAt: string | null;
  welcomeSmsStatus: string;
  cancellation: CancellationCommand | null;
};

export type StartCheckout = Pick<CheckoutOffer, "serviceId" | "offerVersion" | "termsVersion"> & {
  countryCode: string;
  nationalNumber: string;
  acceptedTerms: boolean;
};

export class CheckoutApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
    readonly code?: string,
    readonly attemptsRemaining?: number,
    readonly retryAfter?: number,
  ) {
    super(message);
    this.name = "CheckoutApiError";
  }
}

const period = { Daily: "day", Weekly: "week", Monthly: "month" };

export function formatCheckoutPrice({ price, currency, cycle }: CheckoutPrice) {
  return {
    amount: new Intl.NumberFormat("en-US", { style: "currency", currency }).format(price),
    period: period[cycle],
  };
}

async function checkoutRequest(path: string, init: RequestInit = {}): Promise<Response> {
  const response = await fetch(`${dotnetApiUrl}/checkout/${path}`, {
    ...init, credentials: "include", cache: "no-store",
  });
  if (response.ok) return response;

  const problem: { detail?: string; code?: string; attemptsRemaining?: number | null } | null =
    await response.json().catch(() => null);
  const retryAfter = Number(response.headers.get("retry-after"));
  throw new CheckoutApiError(
    problem?.detail ?? `Checkout returned HTTP ${response.status}. Try again.`,
    response.status, problem?.code, problem?.attemptsRemaining ?? undefined,
    retryAfter > 0 ? retryAfter : undefined,
  );
}

function post(body: object, key?: string): RequestInit {
  const headers = new Headers({ "Content-Type": "application/json" });
  if (key) headers.set("Idempotency-Key", key);
  return { method: "POST", headers, body: JSON.stringify(body) };
}

export async function getCheckoutOffer(signal: AbortSignal): Promise<CheckoutOffer> {
  return (await checkoutRequest("offers/1", { signal })).json();
}

export async function getCheckoutSession(signal: AbortSignal): Promise<PendingCheckout | VerifiedCheckout | null> {
  try {
    return (await checkoutRequest("session", { signal })).json();
  } catch (error) {
    if (error instanceof CheckoutApiError && error.code === "checkout_not_found") return null;
    throw error;
  }
}

export async function startCheckout(input: StartCheckout, key: string): Promise<PendingCheckout> {
  return (await checkoutRequest("start", post(input, key))).json();
}

export async function resendCheckoutCode(): Promise<PendingCheckout> {
  return (await checkoutRequest("resend", post({}))).json();
}

export async function verifyCheckoutCode(code: string, key: string): Promise<VerifiedCheckout> {
  return (await checkoutRequest("verify", post({ code }, key))).json();
}

export async function getCheckoutReceipt(signal: AbortSignal): Promise<CheckoutReceipt> {
  return (await checkoutRequest("receipt", { signal })).json();
}

export async function resetCheckout(): Promise<void> {
  await checkoutRequest("session", { method: "DELETE" });
}

export function checkoutErrorMessage(error: unknown) {
  return error instanceof CheckoutApiError ? error.message : "Couldn’t reach checkout. Try again.";
}
