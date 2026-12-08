import {
  combineReducers,
  configureStore,
  createListenerMiddleware,
  isFulfilled,
  isPending,
  isRejected,
  type Middleware,
  type UnknownAction,
} from "@reduxjs/toolkit";
import { createStaffSessionRequests } from "@/lib/api/staffClient";
import { toast } from "sonner";
import authReducer, { resetStaffSession } from "./slices/authSlice";
import servicesReducer from "./slices/servicesSlice";
import filtersReducer from "./slices/filtersSlice";
import uiReducer, {
  addToast,
  removeToast,
} from "./slices/uiSlice";
import subscribersReducer from "./subscribersSlice";
import subscriberFiltersReducer from "./slices/subscriberFiltersSlice";
import usersReducer from "./slices/usersSlice";

const appReducer = combineReducers({
  auth: authReducer,
  services: servicesReducer,
  subscribers: subscribersReducer,
  users: usersReducer,
  subscriberFilters: subscriberFiltersReducer,
  filters: filtersReducer,
  ui: uiReducer,
});

function rootReducer(state: ReturnType<typeof appReducer> | undefined, action: UnknownAction) {
  if (state && resetStaffSession.match(action)) return appReducer({ auth: state.auth }, action);
  return appReducer(state, action);
}

export const makeStore = () => {
  const toastListener = createListenerMiddleware();
  const staffRequests = new Set<string>();
  const dropStaleStaffResults: Middleware = () => (next) => (action) => {
    if (resetStaffSession.match(action)) staffRequests.clear();
    if ((isPending(action) || isFulfilled(action) || isRejected(action))
      && (action.type.startsWith("services/") || action.type.startsWith("subscribers/") || action.type.startsWith("users/"))) {
      if (isPending(action)) staffRequests.add(action.meta.requestId);
      else if (!staffRequests.delete(action.meta.requestId)) return action;
    }
    return next(action);
  };

  toastListener.startListening({
    actionCreator: addToast,
    effect: (action, listenerApi) => {
      const notification = action.payload;

      if (notification.type === "success") {
        toast.success(notification.message, {
          id: notification.id,
        });
      } else {
        toast.error(notification.message, {
          id: notification.id,
        });
      }

      listenerApi.dispatch(removeToast(notification.id));
    },
  });

  return configureStore({
    reducer: rootReducer,
    // Redux DevTools can retain prior state snapshots containing access JWTs.
    devTools: false,
    middleware: (getDefaultMiddleware) =>
      getDefaultMiddleware({ thunk: { extraArgument: createStaffSessionRequests() } })
        .prepend(toastListener.middleware, dropStaleStaffResults),
  });
};

export type AppStore = ReturnType<typeof makeStore>;

export type RootState = ReturnType<AppStore["getState"]>;

export type AppDispatch = AppStore["dispatch"];
