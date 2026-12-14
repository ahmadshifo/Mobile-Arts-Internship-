"use client";

import { useEffect } from "react";
import { useAppDispatch, useAppSelector } from "@/store/hooks";
import { refreshSession } from "@/store/slices/authSlice";

export function useStaffSession() {
  const dispatch = useAppDispatch();
  const session = useAppSelector((state) => state.auth);

  useEffect(() => {
    if (session.status === "idle") void dispatch(refreshSession());
  }, [dispatch, session.status]);

  return session;
}
