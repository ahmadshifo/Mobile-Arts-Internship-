import { createAsyncThunk, createSlice } from "@reduxjs/toolkit";

import { cancelSubscription, getSubscriberById, getSubscribers } from "@/lib/api/subscribers";
import type { Subscriber, SubscriberFilters, SubscriberPage, UnsubscribeInput } from "@/types/subscriber";
import { createStaffRequest, type StaffThunkConfig } from "./slices/authSlice";
import type { RootState } from "./store";

type RequestStatus = "idle" | "loading" | "succeeded" | "failed";

type RequestState = {
  status: RequestStatus;
  error: string | null;
  requestId: string | null;
};

type SubscribersState = {
  unsubscribeRequests: Partial<
    Record<number, { loading: boolean; error: string | null }>
  >;
  page: SubscriberPage | null;
  listRevision: number;
  selectedSubscriber: Subscriber | null;
  selectedId: number | null;
  listRequest: RequestState;
  detailRequest: RequestState;
};

function initialRequest(): RequestState {
  return { status: "idle", error: null, requestId: null };
}

const initialState: SubscribersState = {
  unsubscribeRequests: {},
  page: null,
  listRevision: 0,
  selectedSubscriber: null,
  selectedId: null,
  listRequest: initialRequest(),
  detailRequest: initialRequest(),
};

type SubscriberThunkConfig = StaffThunkConfig & {
  state: StaffThunkConfig["state"] & { subscribers: SubscribersState };
};

export const fetchSubscribers = createAsyncThunk<SubscriberPage, SubscriberFilters, SubscriberThunkConfig>(
  "subscribers/fetchSubscribers",
  (filters, context) => getSubscribers(createStaffRequest(context), filters, context.signal),
);

export const fetchSubscriberById = createAsyncThunk<Subscriber | null, number, SubscriberThunkConfig>(
  "subscribers/fetchSubscriberById",
  (id, context) => getSubscriberById(createStaffRequest(context), id, context.signal),
);
export const unsubscribeSubscriber = createAsyncThunk<
  Subscriber,
  UnsubscribeInput,
  SubscriberThunkConfig
>(
  "subscribers/unsubscribe",
  (input, context) => cancelSubscription(createStaffRequest(context), input, context.signal),
  {
    condition: ({ id }, { getState }) => {
      const state = getState();
      return !state.subscribers.unsubscribeRequests[id]?.loading;
    },
  },
);

const subscribersSlice = createSlice({
  name: "subscribers",
  initialState,
  reducers: {},
  extraReducers: (builder) => {
    builder
      .addCase(unsubscribeSubscriber.pending, (state, action) => {
        const id = action.meta.arg.id;
        state.unsubscribeRequests[id] = {
          loading: true,
          error: null,
        };
      })
      .addCase(unsubscribeSubscriber.fulfilled, (state, action) => {
        const saved = action.payload;

        state.listRevision++;
        if (state.selectedId === saved.id) {
          state.selectedSubscriber = saved;
          state.detailRequest = { status: "succeeded", error: null, requestId: null };
        }

        state.unsubscribeRequests[saved.id] = {
          loading: false,
          error: null,
        };
    })
    .addCase(unsubscribeSubscriber.rejected, (state, action) => {
      const id = action.meta.arg.id;
      state.unsubscribeRequests[id] = {
        loading: false,
        error: action.error.message || "Couldn’t unsubscribe. Please try again.",
      };
    });
    builder
      .addCase(fetchSubscribers.pending, (state, action) => {
        state.listRequest = {
          status: "loading",
          error: null,
          requestId: action.meta.requestId,
        };
      })
      .addCase(fetchSubscribers.fulfilled, (state, action) => {
        if (state.listRequest.requestId !== action.meta.requestId) return;

        state.page = action.payload;
        state.listRequest = {
          status: "succeeded",
          error: null,
          requestId: null,
        };
      })
      .addCase(fetchSubscribers.rejected, (state, action) => {
        if (state.listRequest.requestId !== action.meta.requestId) return;

        state.listRequest = action.meta.aborted
          ? initialRequest()
          : {
              status: "failed",
              error: action.error.message ?? "Could not load subscribers.",
              requestId: null,
            };
      })
      .addCase(fetchSubscriberById.pending, (state, action) => {
        state.selectedId = action.meta.arg;
        state.selectedSubscriber = null;
        state.detailRequest = {
          status: "loading",
          error: null,
          requestId: action.meta.requestId,
        };
      })
      .addCase(fetchSubscriberById.fulfilled, (state, action) => {
        if (state.detailRequest.requestId !== action.meta.requestId) return;

        state.selectedSubscriber = action.payload;
        state.detailRequest = {
          status: "succeeded",
          error: null,
          requestId: null,
        };
      })
      .addCase(fetchSubscriberById.rejected, (state, action) => {
        if (state.detailRequest.requestId !== action.meta.requestId) return;

        state.detailRequest = action.meta.aborted
          ? initialRequest()
          : {
              status: "failed",
              error: action.error.message ?? "Could not load subscriber.",
              requestId: null,
            };
      });
  },
});

export const selectSubscribersPage = (state: RootState) =>
  state.subscribers.page;

export const selectSubscribersRequest = (state: RootState) =>
  state.subscribers.listRequest;

export const selectSelectedSubscriber = (state: RootState) =>
  state.subscribers.selectedSubscriber;

export const selectSelectedSubscriberId = (state: RootState) =>
  state.subscribers.selectedId;

export const selectSubscriberDetailRequest = (state: RootState) =>
  state.subscribers.detailRequest;

export default subscribersSlice.reducer;
