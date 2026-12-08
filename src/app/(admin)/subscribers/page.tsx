"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { ChevronLeft, ChevronRight, Search } from "lucide-react";

import PageHeader from "@/components/layout/PageHeader";
import { StaffAccessForm } from "@/components/subscribers/StaffAccessForm";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";

import { useAppDispatch, useAppSelector } from "@/store/hooks";
import {
  fetchSubscribers,
  selectSubscribersRequest,
} from "@/store/subscribersSlice";
import type { SubscriberStatus } from "@/types/subscriber";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";

import {
  changeFilters,
  clearFilters,
  selectSubscriberFilters,
  selectSubscriberPage,
  setPage,
  statusChoices,
} from "@/store/slices/subscriberFiltersSlice";

const statusStyles: Record<SubscriberStatus, string> = {
  Active: "bg-[#CCFBF1] text-[#115E59]",
  "Pending OTP": "bg-[#FFEDD5] text-[#9A3412]",
  Failed: "bg-[#FEE2E2] text-[#991B1B]",
  Unsubscribed: "bg-[#E2E8F0] text-[#334155]",
};

const currency = new Intl.NumberFormat("en-US", {
  style: "currency",
  currency: "USD",
});

const months = [
  "Jan", "Feb", "Mar", "Apr", "May", "Jun",
  "Jul", "Aug", "Sep", "Oct", "Nov", "Dec",
];

function formatSubscribedDate(isoDate: string) {
  const [year, month, day] = isoDate.slice(0, 10).split("-");
  return `${day} ${months[Number(month) - 1]} ${year}`;
}

const columns = [
  "Phone number",
  "Service",
  "Operator",
  "Subscribed",
  "Total paid",
  "Status",
  "Actions",
];

export default function SubscribersPage() {
  const dispatch = useAppDispatch();
  const filters = useAppSelector(selectSubscriberFilters);
  const result = useAppSelector(selectSubscriberPage);
  const request = useAppSelector(selectSubscribersRequest);
  const revision = useAppSelector((state) => state.subscribers.listRevision);
  const [attempt, setAttempt] = useState(0);
  const retry = () => setAttempt((previous) => previous + 1);

  useEffect(() => {
    let current = true;
    const pendingRequest = dispatch(fetchSubscribers(filters));
    void pendingRequest.then((action) => {
      if (!current || !fetchSubscribers.fulfilled.match(action)) return;
      const { totalCount, pageSize, page } = action.payload;
      const lastPage = Math.max(1, Math.ceil(totalCount / pageSize));
      if (page > lastPage) dispatch(setPage(lastPage));
    });

    return () => {
      current = false;
      pendingRequest.abort();
    };
  }, [dispatch, filters, attempt, revision]);

  const isLoading = request.status === "idle" || request.status === "loading";

  return (
    <>
      <PageHeader
        title="Subscribers"
        description="Everyone who subscribed through carrier billing"
        actions={
           <div className="flex w-full flex-wrap items-center gap-3">
            <div className="relative min-w-0 flex-1 sm:w-64 sm:flex-none">
               <label htmlFor="subscriber-phone" className="sr-only">
                Search by phone number
               </label>

               <Search
                aria-hidden="true"
                className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
               />

               <Input
                id="subscriber-phone"
                type="search"
                maxLength={64}
                inputMode="numeric"
                placeholder="Search phone number"
                value={filters.phone}
                onChange={(event) =>
                   dispatch(changeFilters({ phone: event.target.value }))
                }
                className="h-11 pl-9"
               />
           </div>

           <Select
               value={String(filters.serviceId)}
               onValueChange={(value) =>
                dispatch(changeFilters({
                   serviceId: value === "all" ? "all" : Number(value),
               }))
               }
           >
               <SelectTrigger
                aria-label="Filter by service"
                className="min-w-36 data-[size=default]:h-11"
               >
                  <SelectValue placeholder="All services" />
               </SelectTrigger>

               <SelectContent>
                  <SelectItem value="all">All services</SelectItem>
                  {result.services.map((service) => (
                   <SelectItem key={service.id} value={String(service.id)}>
                      {service.name}
                      </SelectItem>
                  ))}
                  </SelectContent>
              </Select>
           </div>
          }
       />

      <main className="min-w-0 px-4 py-7 sm:px-8">
        {request.status === "succeeded" && (
            <div
                role="group"
                aria-label="Filter by status"
                className="mb-5 flex flex-wrap gap-2"
            >
                {statusChoices.map((status) => {
                const selected = filters.status === status;

                return (
                    <Button
                        key={status}
                        type="button"
                        variant="outline"
                        aria-pressed={selected}
                        onClick={() => dispatch(changeFilters({ status }))}
                        className={`h-10 gap-2 rounded-full px-3.5 ${
                            selected
                            ? "border-slate-900 bg-slate-900 text-white hover:bg-slate-800 hover:text-white"
                            : ""
                        }`}
                    >
                    {status}
                    <span
                        className={`rounded-full px-2 text-xs ${
                            selected ? "bg-slate-700 text-white" : "bg-slate-100 text-slate-700"
                        }`}
                    >
                            {result.counts[status]}
                        </span>
                      </Button>
                    );
                })}
            </div>
            )}
        {request.status === "failed" ? (
          <div className="rounded-xl border bg-card p-6">
            <div role="alert">
              <h2 className="font-semibold">Couldn’t load subscribers</h2>
              <p className="mt-1 text-sm text-muted-foreground">
                {request.error ?? "Please try again."}
              </p>
            </div>

            {request.needsStaffAccess ? (
              <div className="mt-4"><StaffAccessForm onSaved={retry} /></div>
            ) : (
              <Button type="button" variant="outline" className="mt-4" onClick={retry}>
                Retry
              </Button>
            )}
          </div>
        ) : (
          <section
            aria-label="Subscriber list"
            className="overflow-hidden rounded-xl border bg-card"
          >
            {isLoading && (
              <p role="status" className="sr-only">
                Loading subscribers…
              </p>
            )}

            <Table
              aria-label="Subscribers"
              aria-busy={isLoading}
              className="min-w-[860px] text-sm"
            >
              <TableHeader className="bg-slate-50">
                <TableRow className="hover:bg-transparent">
                  {columns.map((column) => (
                    <TableHead
                      key={column}
                      scope="col"
                      className={`px-4 py-3 font-semibold text-slate-600 first:pl-5 ${
                        column === "Total paid" ? "text-right" : ""
                      }`}
                    >
                      {column === "Actions" ? (
                        <span className="sr-only">Actions</span>
                      ) : (
                        column
                      )}
                    </TableHead>
                  ))}
                </TableRow>
              </TableHeader>

              <TableBody>
                {isLoading
                  ? Array.from({ length: 8 }, (_, index) => (
                      <TableRow key={index} aria-hidden="true">
                        {columns.map((column) => (
                          <TableCell key={column} className="px-4 py-5">
                            <Skeleton className="h-4 w-20" />
                          </TableCell>
                        ))}
                      </TableRow>
                    ))
                  : result.rows.map((subscriber) => (
                      <TableRow key={subscriber.id}>
                        <TableCell className="py-3.5 pr-4 pl-5 font-mono">
                          {subscriber.maskedPhoneNumber}
                        </TableCell>

                        <TableCell className="px-4 font-medium">
                          {subscriber.serviceName}
                        </TableCell>

                        <TableCell className="px-4">
                          {subscriber.operator}
                        </TableCell>

                        <TableCell className="px-4 text-slate-600">
                          <time dateTime={subscriber.subscribedAt}>
                            {formatSubscribedDate(subscriber.subscribedAt)}
                          </time>
                        </TableCell>

                        <TableCell className="px-4 text-right font-semibold tabular-nums">
                          {currency.format(subscriber.totalPaid)}
                        </TableCell>

                        <TableCell className="px-4">
                          <Badge
                            className={`h-auto rounded-full px-2.5 py-1 font-semibold ${statusStyles[subscriber.status]}`}
                          >
                            {subscriber.status}
                          </Badge>
                        </TableCell>

                        <TableCell className="py-3.5 pr-5 pl-4 text-right">
                          <Button
                            asChild
                            variant="outline"
                            className="h-9 gap-1.5 px-3.5"
                          >
                            <Link
                              href={`/subscribers/${subscriber.id}`}
                              aria-label={`View ${subscriber.maskedPhoneNumber}, ${subscriber.serviceName}`}
                            >
                              View
                              <ChevronRight
                                className="size-3.5"
                                aria-hidden="true"
                              />
                            </Link>
                          </Button>
                        </TableCell>
                      </TableRow>
                    ))}
              </TableBody>
            </Table>

            {request.status === "succeeded" && (
                <>
                    {result.total === 0 && (
                    <div className="space-y-3 px-5 py-12 text-center">
                        <p role="status" className="text-muted-foreground">
                        {result.databaseEmpty
                            ? "No subscribers yet."
                            : "No subscribers match these filters."}
                        </p>

                        {!result.databaseEmpty && (
                        <Button
                            type="button"
                            variant="outline"
                            onClick={() => dispatch(clearFilters())}
                        >
                            Clear filters
                        </Button>
                        )}
                    </div>
                    )}

                    <nav
                        aria-label="Subscriber pagination"
                        className="flex flex-wrap items-center justify-between gap-3 border-t px-5 py-3.5"
                    >
                    <p aria-live="polite" className="text-sm text-muted-foreground">
                        {result.total === 0
                        ? "0 results"
                        : `Showing ${result.first}–${result.last} of ${result.total}`}
                    </p>

                    <div className="flex flex-wrap items-center gap-1.5">
                        <Button
                            type="button"
                            variant="outline"
                            aria-label="Previous page"
                            disabled={result.page === 1}
                            onClick={() => dispatch(setPage(result.page - 1))}
                            className="size-10"
                        >
                        <ChevronLeft aria-hidden="true" />
                        </Button>

                        {Array.from({ length: result.pageCount }, (_, index) => {
                        const pageNumber = index + 1;
                        const current = pageNumber === result.page;

                        return (
                            <Button
                                key={pageNumber}
                                type="button"
                                variant={current ? "default" : "outline"}
                                aria-label={`Page ${pageNumber}`}
                                aria-current={current ? "page" : undefined}
                                onClick={() => dispatch(setPage(pageNumber))}
                                className="size-10"
                            >
                            {pageNumber}
                            </Button>
                        );
                        })}

                        <Button
                            type="button"
                            variant="outline"
                            aria-label="Next page"
                            disabled={result.page === result.pageCount}
                            onClick={() => dispatch(setPage(result.page + 1))}
                            className="size-10"
                        >
                        <ChevronRight aria-hidden="true" />
                        </Button>
                      </div>
                    </nav>
                  </>
                )}
          </section>
        )}
      </main>
    </>
  );
}
