export type SubscriberStatus = "Active" | "Pending OTP" | "Failed" | "Unsubscribed";
export type SubscriberStatusFilter = SubscriberStatus | "All";

export type SubscriberFilters = {
  phone: string;
  serviceId: number | "all";
  status: SubscriberStatusFilter;
  page: number;
};

export type SubscriberRow = {
  id: number;
  maskedPhoneNumber: string;
  serviceId: number;
  serviceName: string;
  operator: string;
  subscribedAt: string;
  totalPaid: number;
  status: SubscriberStatus;
  serviceDeleted: boolean;
};

export type Subscriber = SubscriberRow & {
  canUnsubscribe: boolean;
  refundableCharge: { chargeId: number; amount: number; currency: string } | null;
  cancellation: { reason: string | null; occurredAt: string | null; refundedAmount: number } | null;
  billingDetails: {
    subscriptionCode: string | null;
    operatorCountry: string | null;
    priceLabel: string | null;
    channel: string | null;
    trialEndsOn: string | null;
    nextRenewalOn: string | null;
    successfulCharges: number | null;
    failedCharges: number | null;
    daysSubscribed: number | null;
    charges: { chargeId: number; transactionId: string | null; date: string; amount: number; result: string }[];
    activity: { title: string; occurredAt: string }[];
  };
};

export type SubscriberPage = {
  items: SubscriberRow[];
  totalCount: number;
  page: number;
  pageSize: number;
  hasAnySubscriptions: boolean;
  counts: Record<SubscriberStatusFilter, number>;
  serviceOptions: { id: number; name: string }[];
};

export type UnsubscribeInput = {
  id: number;
  reason: string;
  refundChargeId: number | null;
  requestId: string;
};
