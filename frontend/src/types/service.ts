import {
  BILLING_CYCLES,
  SERVICE_CATEGORIES,
  SERVICE_STATUSES,
  TRIAL_DAYS,
} from "@/lib/constants/service";

export type ServiceCategory = (typeof SERVICE_CATEGORIES)[number];

export type Operator = { id: number; name: string };

export type BillingCycle = (typeof BILLING_CYCLES)[number];

export type TrialDays = (typeof TRIAL_DAYS)[number];

export type ServiceStatus = (typeof SERVICE_STATUSES)[number];

export type ServiceListItem = {
  id: number;
  name: string;
  provider: string;
  operatorId: number;
  operatorName: string;
  price: number;
  cycle: BillingCycle;
  trialDays: TrialDays;
  status: ServiceStatus;
  subscribers: number;
};

export type Service = ServiceListItem & {
  category: ServiceCategory;
  description: string | null;
  keyword: string;
  shortcode: string;
  notificationUrl: string;
  sendWelcomeSms: boolean;
  createdAt: string;
};
