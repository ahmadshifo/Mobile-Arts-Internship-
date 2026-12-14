import { createSlice, type PayloadAction, type ThunkAction, type UnknownAction } from "@reduxjs/toolkit";
import { z } from "zod";
import {
  readStaffJson, requireStaffSuccess, sendStaffRequest, StaffApiError,
  type StaffRequest, type StaffSessionRequests,
} from "@/lib/api/staffClient";
import { recordStaffSignOut, staffSignOutRequested } from "@/lib/staffSession";
import { staffRoles } from "@/types/staff";

const staffUser = z.object({
  id: z.string(),
  email: z.string(),
  fullName: z.string(),
  role: z.enum(staffRoles),
  mustChangePassword: z.boolean(),
});
const accessSession = z.object({
  user: staffUser,
  accessToken: z.string().min(1),
  expiresAt: z.string().datetime({ offset: true }),
});

export type StaffUser = z.infer<typeof staffUser>;
type AccessSession = z.infer<typeof accessSession>;
type Credentials = { email: string; password: string };
type PasswordChange = { currentPassword: string; newPassword: string };

type AuthState = {
  user: StaffUser | null;
  accessToken: string | null;
  status: "idle" | "loading" | "authenticated" | "unauthenticated";
  error: string | null;
  generation: number;
};

export type StaffThunkConfig = {
  state: { auth: AuthState };
  extra: StaffSessionRequests;
};

type AuthThunk<T> = ThunkAction<Promise<T>, StaffThunkConfig["state"], StaffSessionRequests, UnknownAction>;

const initialState: AuthState = {
  user: null, accessToken: null, status: "idle", error: null, generation: 0,
};

const authSlice = createSlice({
  name: "auth",
  initialState,
  reducers: {
    resetStaffSession(state, action: PayloadAction<{ loading?: boolean; error?: string } | undefined>) {
      return {
        ...initialState,
        generation: state.generation + 1,
        status: action.payload?.loading ? "loading" : "unauthenticated",
        error: action.payload?.error ?? null,
      };
    },
    restoring(state) {
      if (!state.user) state.status = "loading";
      state.error = null;
    },
    sessionReceived(state, action: PayloadAction<AccessSession>) {
      state.status = "authenticated";
      state.user = action.payload.user;
      state.accessToken = action.payload.accessToken;
      state.error = null;
    },
    profileReceived(state, action: PayloadAction<StaffUser>) {
      state.user = action.payload;
    },
    sessionError(state, action: PayloadAction<string>) {
      if (!state.user) state.status = "unauthenticated";
      state.error = action.payload;
    },
  },
});

export const { resetStaffSession } = authSlice.actions;
const { restoring, sessionReceived, profileReceived, sessionError } = authSlice.actions;
const expired = "Your staff session has expired. Sign in again.";
const post = { method: "POST" } as const;

function authError(error: unknown) {
  if (error instanceof TypeError) return "Cannot reach the .NET API. Check that it is running and try again.";
  return error instanceof Error ? error.message : "Unable to complete this staff request.";
}

async function requestSession(path: "auth/login" | "auth/refresh", init?: RequestInit) {
  const response = await sendStaffRequest(path, init ?? post);
  return readAccessSession(response);
}

async function readAccessSession(response: Response) {
  const result = accessSession.safeParse(await readStaffJson<unknown>(response));
  if (!result.success) throw new Error("The API returned an invalid staff session.");
  return result.data;
}

// A thunk closure keeps credentials out of Redux action metadata.
export function login(credentials: Credentials): AuthThunk<boolean> {
  return (dispatch, getState, requests) => {
    dispatch(resetStaffSession({ loading: true }));
    const { generation } = getState().auth;

    return requests.serialize(async () => {
      if (getState().auth.generation !== generation) return false;
      try {
        const session = await requestSession("auth/login", {
          ...post, headers: { "Content-Type": "application/json" }, body: JSON.stringify(credentials),
        });
        if (getState().auth.generation !== generation) return false;
        recordStaffSignOut(false);
        dispatch(sessionReceived(session));
        return true;
      } catch (error) {
        if (getState().auth.generation === generation) dispatch(sessionError(authError(error)));
        return false;
      }
    });
  };
}

export function refreshSession(): AuthThunk<boolean> {
  return (dispatch, getState, requests) => {
    const { generation, status } = getState().auth;
    if (staffSignOutRequested()) {
      if (status !== "unauthenticated") dispatch(resetStaffSession(undefined));
      return Promise.resolve(false);
    }

    return requests.refresh(generation, async () => {
      if (getState().auth.generation !== generation || staffSignOutRequested()) return false;
      dispatch(restoring());
      try {
        const session = await requestSession("auth/refresh");
        if (getState().auth.generation !== generation) return false;
        dispatch(sessionReceived(session));
        return true;
      } catch (error) {
        if (getState().auth.generation !== generation) return false;
        if (error instanceof StaffApiError && (error.status === 401 || error.status === 403)) {
          const message = error.status === 403 ? error.message : getState().auth.user ? expired : undefined;
          dispatch(resetStaffSession({ error: message }));
        } else {
          dispatch(sessionError(authError(error)));
        }
        return false;
      }
    });
  };
}

export function logout(): AuthThunk<boolean> {
  return (dispatch, getState, requests) => {
    const { accessToken } = getState().auth;
    recordStaffSignOut(true);
    dispatch(resetStaffSession(undefined));
    const { generation } = getState().auth;

    return requests.serialize(async () => {
      try {
        const options = { ...post, keepalive: true };
        if (accessToken) {
          const reply = await sendStaffRequest("auth/logout", options, accessToken);
          if (reply.status !== 401) {
            await requireStaffSuccess(reply);
            return true;
          }
        }

        // The bearer may have expired while a still-valid refresh cookie remains.
        // Obtain a bearer for revocation without putting either credential back in Redux.
        const reply = await sendStaffRequest("auth/refresh", options);
        if (reply.status === 401) return true;
        const session = await readAccessSession(reply);
        await requireStaffSuccess(await sendStaffRequest("auth/logout", options, session.accessToken));
        return true;
      } catch (error) {
        if (getState().auth.generation === generation) {
          dispatch(sessionError(`Could not confirm server sign-out. ${authError(error)}`));
        }
        return false;
      }
    });
  };
}

type RequestContext = {
  getState: () => StaffThunkConfig["state"];
  dispatch: {
    (action: ReturnType<typeof resetStaffSession>): unknown;
    (thunk: AuthThunk<boolean>): Promise<boolean>;
  };
};

// Bind a business operation (including all pages of a list) to the session that
// started it. A later sign-in or sign-out invalidates every outstanding result.
export function createStaffRequest(
  { getState, dispatch }: RequestContext,
  serialize?: StaffSessionRequests["serialize"],
): StaffRequest {
  const { generation } = getState().auth;

  return async (path, read, init = {}) => {
    const check = () => {
      init.signal?.throwIfAborted();
      if (getState().auth.generation !== generation) {
        throw new DOMException("The staff session changed.", "AbortError");
      }
    };
    const send = (token: string | null) => {
      const request = () => {
        check();
        return sendStaffRequest(path, init, token);
      };
      return serialize ? serialize(request) : request();
    };

    try {
      check();
      const token = getState().auth.accessToken;
      let reply = await send(token);
      check();
      if (reply.status === 401 && token) {
        // A late 401 for an older bearer can use the token already installed by
        // another request. Concurrent 401s for the current bearer share a refresh.
        if (getState().auth.accessToken === token && !await dispatch(refreshSession())) {
          check();
          throw new Error(getState().auth.error ?? expired);
        }
        check();
        const renewedToken = getState().auth.accessToken;
        reply = await send(renewedToken);
        check();
        if (reply.status === 401 && getState().auth.accessToken === renewedToken) {
          recordStaffSignOut(true);
          dispatch(resetStaffSession({ error: expired }));
          check();
        }
      }
      return await read(reply);
    } finally {
      check();
    }
  };
}

export function changePassword(passwords: PasswordChange): AuthThunk<boolean> {
  return async (dispatch, getState, requests) => {
    const { generation } = getState().auth;
    // The API clears its refresh cookie on 204. Serialize each attempt with
    // other cookie writes, leaving the queue free to refresh if a bearer expired.
    const request = createStaffRequest({ dispatch, getState }, requests.serialize);
    try {
      await request("auth/change-password", async (response) => {
        await requireStaffSuccess(response);
        if (response.status !== 204) throw new Error("The API could not confirm the password change.");
      }, {
        ...post, headers: { "Content-Type": "application/json" }, body: JSON.stringify(passwords),
      });
    } catch (error) {
      if (getState().auth.generation !== generation) return false;
      throw new Error(authError(error));
    }

    if (getState().auth.generation !== generation) return false;
    recordStaffSignOut(true);
    dispatch(resetStaffSession(undefined));
    return true;
  };
}

export function fetchMe(): AuthThunk<StaffUser> {
  return async (dispatch, getState) => {
    const { accessToken } = getState().auth;
    const user = await createStaffRequest({ dispatch, getState })("auth/me", async (response) => {
      const result = staffUser.safeParse(await readStaffJson<unknown>(response));
      if (!result.success) throw new Error("The API returned an invalid staff profile.");
      return result.data;
    });
    // A concurrent refresh may already have installed a profile based on a newer role.
    if (getState().auth.accessToken === accessToken) dispatch(profileReceived(user));
    return user;
  };
}

export default authSlice.reducer;
