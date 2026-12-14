import {
  createSelector,
  createSlice,
  type PayloadAction,
} from "@reduxjs/toolkit";

import type { RootState } from "@/store/store";
import { selectSubscribersPage } from "@/store/subscribersSlice";
import type { SubscriberFilters, SubscriberStatusFilter } from "@/types/subscriber";

export const statusChoices = [
  "All",
  "Active",
  "Pending OTP",
  "Failed",
  "Unsubscribed",
] as const;

type Filters = Omit<SubscriberFilters, "page">;

const initialState: SubscriberFilters = {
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

const emptyCounts: Record<SubscriberStatusFilter, number> = {
  All: 0, Active: 0, "Pending OTP": 0, Failed: 0, Unsubscribed: 0,
};

export const selectSubscriberPage = createSelector(
  [selectSubscribersPage],
  (data) => {
    const total = data?.totalCount ?? 0;
    const pageSize = data?.pageSize ?? 8;
    const pageCount = Math.max(1, Math.ceil(total / pageSize));
    const page = Math.min(pageCount, data?.page ?? 1);
    const start = (page - 1) * pageSize;

    return {
      counts: data?.counts ?? emptyCounts,
      rows: data?.items ?? [],
      services: data?.serviceOptions ?? [],
      total,
      page,
      pageCount,
      first: total === 0 ? 0 : start + 1,
      last: Math.min(start + pageSize, total),
      databaseEmpty: !data?.hasAnySubscriptions,
    };
  },
);
