import type {
  Subscriber, SubscriberFilters, SubscriberPage, SubscriberRow, SubscriberStatus, UnsubscribeInput,
} from "@/types/subscriber";
import { staffError, staffHeaders } from "./staffAccess";
import { dotnetApiUrl } from "./urls";

type ApiRow = Pick<SubscriberRow, "maskedPhoneNumber" | "subscribedAt" | "totalPaid"> & {
  subscriptionId: number;
  service: { id: number; name: string; isDeleted: boolean };
  billingOperator: { name: string; countryName: string | null };
  status: Exclude<SubscriberStatus, "Pending OTP"> | "PendingOtp";
  currency: string;
};

type BillingDetails = Subscriber["billingDetails"];

type ApiDetail = ApiRow & Pick<Subscriber, "canUnsubscribe" | "refundableCharge" | "cancellation"> &
  Pick<BillingDetails, "subscriptionCode" | "channel" | "successfulCharges" | "failedCharges" | "daysSubscribed" | "activity"> & {
    price: number | null;
    cycle: "Daily" | "Weekly" | "Monthly" | null;
    trialEndsAt: string | null;
    nextRenewalAt: string | null;
    charges: (Omit<BillingDetails["charges"][number], "date"> & { occurredAt: string })[];
  };

type ApiPage = Omit<SubscriberPage, "items" | "counts"> & {
  items: ApiRow[];
  statusCounts: { all: number; active: number; pendingOtp: number; failed: number; unsubscribed: number };
};

function toRow(row: ApiRow): SubscriberRow {
  return {
    id: row.subscriptionId,
    maskedPhoneNumber: row.maskedPhoneNumber,
    serviceId: row.service.id,
    serviceName: row.service.name,
    serviceDeleted: row.service.isDeleted,
    operator: row.billingOperator.name,
    subscribedAt: row.subscribedAt,
    totalPaid: row.totalPaid,
    status: row.status === "PendingOtp" ? "Pending OTP" : row.status,
  };
}

const periods = { Daily: "day", Weekly: "week", Monthly: "month" };

function toDetail(detail: ApiDetail): Subscriber {
  const format = new Intl.NumberFormat("en-US", { style: "currency", currency: detail.currency });
  return {
    ...toRow(detail),
    canUnsubscribe: detail.canUnsubscribe,
    refundableCharge: detail.refundableCharge,
    cancellation: detail.cancellation,
    billingDetails: {
      subscriptionCode: detail.subscriptionCode,
      operatorCountry: detail.billingOperator.countryName,
      priceLabel: detail.price !== null && detail.cycle
        ? `${format.format(detail.price)} / ${periods[detail.cycle]}` : null,
      channel: detail.channel,
      trialEndsOn: detail.trialEndsAt,
      nextRenewalOn: detail.nextRenewalAt,
      successfulCharges: detail.successfulCharges,
      failedCharges: detail.failedCharges,
      daysSubscribed: detail.daysSubscribed,
      charges: detail.charges.map(({ occurredAt, ...charge }) => ({ ...charge, date: occurredAt })),
      activity: detail.activity,
    },
  };
}

async function readResponse<T>(response: Response): Promise<T> {
  if (response.ok) return response.json();

  if (response.status === 401) throw staffError("Enter a valid staff access token to continue.");
  if (response.status === 403) throw staffError("This staff token lacks permission for this action.");

  const problem: { detail?: string; errors?: Record<string, string[]> } | null =
    await response.json().catch(() => null);
  const validation = Object.values(problem?.errors ?? {}).flat().join(" ");
  throw new Error(validation || problem?.detail || `The .NET API returned HTTP ${response.status}. Try again.`);
}

export async function getSubscribers(filters: SubscriberFilters, signal?: AbortSignal): Promise<SubscriberPage> {
  const query = new URLSearchParams({ page: String(filters.page), pageSize: "8" });
  if (filters.phone) query.set("phone", filters.phone);
  if (filters.serviceId !== "all") query.set("serviceId", String(filters.serviceId));
  if (filters.status !== "All") query.set("status", filters.status === "Pending OTP" ? "PendingOtp" : filters.status);

  const response = await fetch(`${dotnetApiUrl}/subscriptions?${query}`, {
    headers: staffHeaders(), cache: "no-store", signal,
  });
  const { items, statusCounts, ...page } = await readResponse<ApiPage>(response);
  return {
    ...page, items: items.map(toRow),
    counts: {
      All: statusCounts.all, Active: statusCounts.active, "Pending OTP": statusCounts.pendingOtp,
      Failed: statusCounts.failed, Unsubscribed: statusCounts.unsubscribed,
    },
  };
}

export async function getSubscriberById(id: number, signal?: AbortSignal): Promise<Subscriber | null> {
  const response = await fetch(`${dotnetApiUrl}/subscriptions/${id}`, {
    headers: staffHeaders(), cache: "no-store", signal,
  });
  if (response.status === 404) return null;
  return toDetail(await readResponse<ApiDetail>(response));
}

export async function cancelSubscription(input: UnsubscribeInput, signal?: AbortSignal): Promise<Subscriber> {
  const { id, requestId, ...body } = input;
  const headers = staffHeaders();
  headers.set("Content-Type", "application/json");
  headers.set("Idempotency-Key", requestId);

  const response = await fetch(`${dotnetApiUrl}/subscriptions/${id}/unsubscribe`, {
    method: "POST", headers, body: JSON.stringify(body), cache: "no-store", signal,
  });
  return toDetail(await readResponse<ApiDetail>(response));
}
