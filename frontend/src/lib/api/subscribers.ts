import type {
  Subscriber, SubscriberFilters, SubscriberPage, SubscriberRow, SubscriberStatus, UnsubscribeInput,
} from "@/types/subscriber";
import { readStaffJson, type StaffRequest } from "./staffClient";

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

export async function getSubscribers(request: StaffRequest, filters: SubscriberFilters, signal?: AbortSignal): Promise<SubscriberPage> {
  const query = new URLSearchParams({ page: String(filters.page), pageSize: "8" });
  if (filters.phone) query.set("phone", filters.phone);
  if (filters.serviceId !== "all") query.set("serviceId", String(filters.serviceId));
  if (filters.status !== "All") query.set("status", filters.status === "Pending OTP" ? "PendingOtp" : filters.status);

  const { items, statusCounts, ...page } = await request(`subscriptions?${query}`, readStaffJson<ApiPage>, { signal });
  return {
    ...page, items: items.map(toRow),
    counts: {
      All: statusCounts.all, Active: statusCounts.active, "Pending OTP": statusCounts.pendingOtp,
      Failed: statusCounts.failed, Unsubscribed: statusCounts.unsubscribed,
    },
  };
}

export function getSubscriberById(request: StaffRequest, id: number, signal?: AbortSignal): Promise<Subscriber | null> {
  return request(`subscriptions/${id}`, async (reply) =>
    reply.status === 404 ? null : toDetail(await readStaffJson<ApiDetail>(reply)), { signal });
}

export function cancelSubscription(request: StaffRequest, input: UnsubscribeInput, signal?: AbortSignal): Promise<Subscriber> {
  const { id, requestId, ...body } = input;
  return request(`subscriptions/${id}/unsubscribe`, async (reply) =>
    toDetail(await readStaffJson<ApiDetail>(reply)), {
    method: "POST",
    headers: { "Content-Type": "application/json", "Idempotency-Key": requestId },
    body: JSON.stringify(body),
    signal,
  });
}
