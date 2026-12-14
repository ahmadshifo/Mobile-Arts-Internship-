import { createAsyncThunk, createSlice, type PayloadAction, type ThunkAction, type UnknownAction } from "@reduxjs/toolkit";
import { changeUser, getUsers, postUser } from "@/lib/api/users";
import { hasStaffPermission } from "@/lib/staffPermissions";
import type { CreateStaffAccount, StaffAccount, StaffAccountChange } from "@/types/staff";
import { createStaffRequest, type StaffThunkConfig } from "./authSlice";

type WriteRequest = { loading: boolean; error: string | null };

type UsersState = {
  accounts: StaffAccount[];
  list: {
    status: "idle" | "loading" | "succeeded" | "failed";
    requestId: string | null;
    error: string | null;
  };
  create: WriteRequest;
  updates: Partial<Record<string, WriteRequest>>;
};

const idleWrite: WriteRequest = { loading: false, error: null };
const initialState: UsersState = {
  accounts: [],
  list: { status: "idle", requestId: null, error: null },
  create: idleWrite,
  updates: {},
};

type UsersStore = StaffThunkConfig["state"] & { users: UsersState };
type UsersThunkConfig = StaffThunkConfig & { state: UsersStore; rejectValue: string };

function errorMessage(error: unknown, fallback: string) {
  if (error instanceof TypeError) return "Cannot reach the .NET API. Check that it is running and try again.";
  return error instanceof Error ? error.message : fallback;
}

function saveAccount(state: UsersState, account: StaffAccount) {
  const index = state.accounts.findIndex((row) => row.id === account.id);
  if (index === -1) {
    state.accounts.push(account);
    state.accounts.sort((first, second) => first.email.localeCompare(second.email, undefined, { sensitivity: "base" }));
  } else {
    state.accounts[index] = account;
  }
}

// Keep list reads and writes from overlapping so a slower GET cannot replace a saved row.
export const fetchUsers = createAsyncThunk<StaffAccount[], void, UsersThunkConfig>(
  "users/fetch",
  async (_, context) => {
    try {
      return await getUsers(createStaffRequest(context), context.signal);
    } catch (error) {
      return context.rejectWithValue(errorMessage(error, "Unable to load staff accounts."));
    }
  },
  {
    condition(_, { getState }) {
      const { auth, users } = getState();
      return hasStaffPermission(auth.user, "CanManageUsers") && !users.create.loading
        && !Object.values(users.updates).some((request) => request?.loading);
    },
  },
);

export const updateUser = createAsyncThunk<StaffAccount, { id: string; change: StaffAccountChange }, UsersThunkConfig>(
  "users/update",
  async ({ id, change }, context) => {
    try {
      return await changeUser(createStaffRequest(context), id, change);
    } catch (error) {
      return context.rejectWithValue(errorMessage(error, "Unable to update the staff account."));
    }
  },
  {
    condition({ id }, { getState }) {
      const { auth, users } = getState();
      return hasStaffPermission(auth.user, "CanManageUsers") && auth.user?.id !== id
        && users.list.status !== "loading" && !users.updates[id]?.loading;
    },
  },
);

const usersSlice = createSlice({
  name: "users",
  initialState,
  reducers: {
    clearCreateError(state) {
      state.create.error = null;
    },
    clearUpdateError(state, action: PayloadAction<string>) {
      const request = state.updates[action.payload];
      if (request) request.error = null;
    },
    createStarted(state) {
      state.create = { loading: true, error: null };
    },
    createSaved(state, action: PayloadAction<StaffAccount>) {
      saveAccount(state, action.payload);
      state.create = idleWrite;
    },
    createFailed(state, action: PayloadAction<string>) {
      state.create = { loading: false, error: action.payload };
    },
  },
  extraReducers(builder) {
    builder
      .addCase(fetchUsers.pending, (state, action) => {
        state.list = { status: "loading", requestId: action.meta.requestId, error: null };
      })
      .addCase(fetchUsers.fulfilled, (state, action) => {
        if (state.list.requestId !== action.meta.requestId) return;
        state.accounts = action.payload;
        state.list = { status: "succeeded", requestId: null, error: null };
      })
      .addCase(fetchUsers.rejected, (state, action) => {
        if (state.list.requestId !== action.meta.requestId) return;
        state.list = action.meta.aborted
          ? initialState.list
          : { status: "failed", requestId: null, error: action.payload ?? "Unable to load staff accounts." };
      })
      .addCase(updateUser.pending, (state, action) => {
        state.updates[action.meta.arg.id] = { loading: true, error: null };
      })
      .addCase(updateUser.fulfilled, (state, action) => {
        saveAccount(state, action.payload);
        state.updates[action.meta.arg.id] = idleWrite;
      })
      .addCase(updateUser.rejected, (state, action) => {
        state.updates[action.meta.arg.id] = { loading: false, error: action.payload ?? "Unable to update the staff account." };
      });
  },
});

const { createStarted, createSaved, createFailed, clearCreateError, clearUpdateError } = usersSlice.actions;

// The initial password is sent from the thunk closure. Redux receives request state and the safe account only.
export function createUser(input: CreateStaffAccount): ThunkAction<
  Promise<boolean>, UsersStore, StaffThunkConfig["extra"], UnknownAction
> {
  return async (dispatch, getState) => {
    const { auth, users } = getState();
    if (!hasStaffPermission(auth.user, "CanManageUsers") || users.create.loading || users.list.status === "loading") {
      return false;
    }

    const request = createStaffRequest({ dispatch, getState });
    dispatch(createStarted());
    try {
      const saved = await postUser(request, input);
      if (getState().auth.generation !== auth.generation) return false;
      dispatch(createSaved(saved));
      return true;
    } catch (error) {
      if (getState().auth.generation === auth.generation) {
        dispatch(createFailed(errorMessage(error, "Unable to create the staff account.")));
      }
      return false;
    }
  };
}

export { clearCreateError, clearUpdateError };
export default usersSlice.reducer;
