import {
  createSelector,
  createSlice,
  type PayloadAction,
} from "@reduxjs/toolkit";

import type { RootState } from "@/store/store";
import { selectSubscribers } from "@/store/subscribersSlice";
import type { SubscriberStatus } from "@/types/subscriber";

export const statusChoices = [
  "All",
  "Active",
  "Pending OTP",
  "Failed",
  "Unsubscribed",
] as const;

type StatusChoice = "All" | SubscriberStatus;

type Filters = {
  phone: string;
  serviceId: number | "all";
  status: StatusChoice;
};

const initialState: Filters & { page: number } = {
  phone: "",
  serviceId: "all",
  status: "All",
  page: 1,
};

const slice = createSlice({
  name: "subscriberFilters",
  initialState,
  reducers: {
    changeFilters(state, action: PayloadAction<Partial<Filters>>) {
      Object.assign(state, action.payload);
      state.page = 1;
    },

    setPage(state, action: PayloadAction<number>) {
      state.page = action.payload;
    },

    clearFilters() {
      return initialState;
    },
  },
});

export const { changeFilters, setPage, clearFilters } = slice.actions;
export default slice.reducer;

export const selectSubscriberFilters = (state: RootState) =>
  state.subscriberFilters;

export const selectServiceOptions = createSelector(
  [selectSubscribers],
  (items) => {
    const names = new Map<number, string>();

    for (const item of items) {
      names.set(item.serviceId, item.serviceName);
    }

    return Array.from(names, ([id, name]) => ({ id, name }));
  },
);

const PAGE_SIZE = 8;

function digitsOnly(value: string) {
  return value.replace(/\D/g, "");
}

export const selectSubscriberPage = createSelector(
  [selectSubscribers, selectSubscriberFilters],
  (items, filters) => {
    // First apply the two filters that affect the status counts.
    const digits = digitsOnly(filters.phone);

    const base = items.filter((item) => {
      const matchesService =
        filters.serviceId === "all" || item.serviceId === filters.serviceId;

      const matchesPhone = digitsOnly(item.maskedPhoneNumber).includes(digits);

      return matchesService && matchesPhone;
    });

    const counts: Record<StatusChoice, number> = {
      All: base.length,
      Active: 0,
      "Pending OTP": 0,
      Failed: 0,
      Unsubscribed: 0,
    };

    for (const item of base) {
      counts[item.status] += 1;
    }

    // Then apply the selected status to determine the visible results.
    const matches =
      filters.status === "All"
        ? base
        : base.filter((item) => item.status === filters.status);

    const total = matches.length;
    const pageCount = Math.max(1, Math.ceil(total / PAGE_SIZE));
    const page = Math.min(pageCount, Math.max(1, filters.page));
    const start = (page - 1) * PAGE_SIZE;

    return {
      counts,
      rows: matches.slice(start, start + PAGE_SIZE),
      total,
      page,
      pageCount,
      first: total === 0 ? 0 : start + 1,
      last: Math.min(start + PAGE_SIZE, total),
      databaseEmpty: items.length === 0,
    };
  },
);