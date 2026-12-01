import { createAsyncThunk, createSlice } from "@reduxjs/toolkit";

import { getSubscriberById, getSubscribers } from "@/lib/api/subscribers";
import type { Subscriber } from "@/types/subscriber";
import type { RootState } from "./store";
import { cancelSubscription } from "@/lib/api/cancelSubscription";
import type { UnsubscribeInput } from "@/lib/api/subscribers/cancellation";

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
  items: Subscriber[];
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
  items: [],
  selectedSubscriber: null,
  selectedId: null,
  listRequest: initialRequest(),
  detailRequest: initialRequest(),
};

export const fetchSubscribers = createAsyncThunk(
  "subscribers/fetchSubscribers",
  (_, { signal }) => getSubscribers(signal),
);

export const fetchSubscriberById = createAsyncThunk(
  "subscribers/fetchSubscriberById",
  (id: number, { signal }) => getSubscriberById(id, signal),
);
export const unsubscribeSubscriber = createAsyncThunk<
  Subscriber,
  UnsubscribeInput
>(
  "subscribers/unsubscribe",
  (input, { signal }) => cancelSubscription(input, signal),
  {
    condition: ({ id }, { getState }) => {
      const state = getState() as RootState;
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

        const index = state.items.findIndex((item) => item.id === saved.id);
        if (index >= 0) {
          state.items[index] = saved;
        }

        if (state.selectedSubscriber?.id === saved.id) {
          state.selectedSubscriber = saved;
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

        state.items = action.payload;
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

export const selectSubscribers = (state: RootState) =>
  state.subscribers.items;

export const selectSubscribersRequest = (state: RootState) =>
  state.subscribers.listRequest;

export const selectSelectedSubscriber = (state: RootState) =>
  state.subscribers.selectedSubscriber;

export const selectSelectedSubscriberId = (state: RootState) =>
  state.subscribers.selectedId;

export const selectSubscriberDetailRequest = (state: RootState) =>
  state.subscribers.detailRequest;

export default subscribersSlice.reducer;