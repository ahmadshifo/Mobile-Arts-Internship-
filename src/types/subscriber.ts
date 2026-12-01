export type SubscriberStatus =
  | "Active"
  | "Pending OTP"
  | "Failed"
  | "Unsubscribed";

export type Subscriber = {
  id: number;
  maskedPhoneNumber: string;
  serviceId: number;
  serviceName: string;
  operator: string;
  subscribedAt: string;
  totalPaid: number;
  status: SubscriberStatus;
  serviceDeleted?: boolean;
  billingDetails?: SubscriberBillingDetails;
  cancellation?: {
    reason: string;
    occurredAt: string;
    refundedAmount: number;
  };
};

export type SubscriberCharge = {
  transactionId: string;
  date: string;
  amount: number;
  result: "Charged" | "Failed · low balance" | "Charged (retry)" | "Refunded";
};

export type SubscriberActivity = {
  title: string;
  occurredAt: string;
};

export type SubscriberBillingDetails = {
  subscriptionCode: string;
  operatorCountry: string;
  priceLabel: string;
  channel: string;
  trialEndsOn: string;
  nextRenewalOn: string | null;
  successfulCharges: number;
  failedCharges: number;
  daysSubscribed: number;
  charges: {
    transactionId: string;
    date: string;
    amount: number;
    result: string;
  }[];
  activity: {
    title: string;
    occurredAt: string;
  }[];
};
