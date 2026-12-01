import { useEffect } from "react";
import { useAppDispatch, useAppSelector } from "@/store/hooks";
import { fetchOperators } from "@/store/slices/servicesSlice";

export function useOperators() {
  const dispatch = useAppDispatch();
  const operators = useAppSelector((state) => state.services.operators);
  const request = useAppSelector((state) => state.services.requests.fetchOperators);

  useEffect(() => {
    void dispatch(fetchOperators());
  }, [dispatch]);

  function retry() {
    void dispatch(fetchOperators());
  }

  return { operators, ...request, retry };
}
