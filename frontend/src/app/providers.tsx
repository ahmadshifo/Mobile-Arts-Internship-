"use client";

import { useEffect, useState, type ReactNode } from "react";
import { Provider } from "react-redux";
import { Toaster } from "@/components/ui/sonner";
import { makeStore } from "@/store/store";
import { removeLegacyStaffToken, staffSignOutKey, staffSignOutRequested } from "@/lib/staffSession";
import { resetStaffSession } from "@/store/slices/authSlice";

export default function Providers({
  children,
}: {
  children: ReactNode;
}) {
  const [store] = useState(makeStore);
  useEffect(() => {
    removeLegacyStaffToken();
    function checkRestoredPage(event: PageTransitionEvent) {
      if (event.persisted && staffSignOutRequested()) store.dispatch(resetStaffSession(undefined));
    }
    function checkOtherTab(event: StorageEvent) {
      if (event.key === staffSignOutKey && event.newValue === "1") store.dispatch(resetStaffSession(undefined));
    }
    window.addEventListener("pageshow", checkRestoredPage);
    window.addEventListener("storage", checkOtherTab);
    return () => {
      window.removeEventListener("pageshow", checkRestoredPage);
      window.removeEventListener("storage", checkOtherTab);
    };
  }, [store]);

  return (
    <Provider store={store}>
      {children}

      <Toaster
        theme="light"
        position="bottom-right"
        richColors
        closeButton
      />
    </Provider>
  );
}
