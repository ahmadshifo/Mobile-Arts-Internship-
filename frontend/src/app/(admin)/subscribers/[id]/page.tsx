"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { usePermission } from "@/components/auth/usePermission";
import { UnsubscribeDialog } from "@/components/subscribers/UnsubscribeDialog";
import { useParams } from "next/navigation";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Card,
  CardContent,
  CardHeader,
  CardTitle,
} from "@/components/ui/card";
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
  fetchSubscriberById,
  selectSelectedSubscriber,
  selectSubscriberDetailRequest,
} from "@/store/subscribersSlice";


const currency = new Intl.NumberFormat("en-US", {
  style: "currency",
  currency: "USD",
});

const dateFormat = new Intl.DateTimeFormat("en-GB", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  timeZone: "UTC",
});

function formatDate(value: string) {
  return dateFormat.format(new Date(`${value.slice(0, 10)}T00:00:00Z`));
}

const statusColors = {
  Active: "bg-teal-100 text-teal-800",
  "Pending OTP": "bg-orange-100 text-orange-800",
  Failed: "bg-red-100 text-red-800",
  Unsubscribed: "bg-slate-200 text-slate-700",
};

export default function SubscriberDetailsPage() {
  const { id } = useParams<{ id: string }>();
  const subscriberId = Number(id);
  const validId = /^[1-9]\d*$/.test(id) && Number.isSafeInteger(subscriberId);

  const dispatch = useAppDispatch();
  const mayUnsubscribe = usePermission("CanUnsubscribeSubscribers");
  const subscriber = useAppSelector(selectSelectedSubscriber);
  const request = useAppSelector(selectSubscriberDetailRequest);
  const unsubscribeError = useAppSelector((state) => state.subscribers.unsubscribeRequests[subscriberId]?.error);

  const [attempt, setAttempt] = useState(0);
  const [openedAt] = useState(Date.now);
  const [finishedKey, setFinishedKey] = useState("");
  const requestKey = `${id}:${attempt}:${mayUnsubscribe}`;
  const retry = () => setAttempt((count) => count + 1);

  useEffect(() => {
    if (!validId) return;

    let current = true;
    const pending = dispatch(fetchSubscriberById(subscriberId));

    pending.then(() => {
      if (current) setFinishedKey(requestKey);
    });

    return () => {
      current = false;
      pending.abort();
    };
  }, [dispatch, subscriberId, validId, requestKey]);

  const backLink = (
    <Button asChild variant="outline">
      <Link href="/subscribers">Back to list</Link>
    </Button>
  );

  if (
    validId &&
    (finishedKey !== requestKey || request.status === "loading")
  ) {
    return (
      <section aria-label="Loading subscriber details" aria-busy="true" className="space-y-4">
        <Skeleton className="h-9 w-64" />
        <Skeleton className="h-24 w-full" />
        <Skeleton className="h-64 w-full" />
      </section>
    );
  }

  if (validId && request.status === "failed") {
    return (
      <section className="space-y-4">
        <h1 className="text-2xl font-semibold">Couldn’t load subscriber</h1>
        <p className="text-muted-foreground">
          {request.error ?? "Please try again."}
        </p>
        <div className="flex gap-2">
          <Button onClick={retry}>Retry</Button>
          {backLink}
        </div>
      </section>
    );
  }

  if (!validId || !subscriber || subscriber.id !== subscriberId) {
    return (
      <section className="space-y-4">
        <h1 className="text-2xl font-semibold">Subscriber not found</h1>
        <p className="text-muted-foreground">
          There is no subscription with this ID.
        </p>
        {backLink}
      </section>
    );
  }

  const details = subscriber.billingDetails;
  const canUnsubscribe = mayUnsubscribe && subscriber.canUnsubscribe;
  const activity = details.activity;
  const stats = [
    { label: "Total paid", value: currency.format(subscriber.totalPaid) },
    { label: "Successful charges", value: details?.successfulCharges ?? "—" },
    { label: "Failed charges", value: details?.failedCharges ?? "—" },
    { label: "Days subscribed", value: details?.daysSubscribed ?? "—" },
  ];

  const subscriptionFields = [
    {
      label: "Service",
      value: subscriber.serviceDeleted
        ? `${subscriber.serviceName} (deleted)`
        : subscriber.serviceName,
    },
    {
      label: "Operator",
      value: details.operatorCountry
        ? `${subscriber.operator} · ${details.operatorCountry}`
        : subscriber.operator,
    },
    { label: "Price", value: details?.priceLabel ?? "—" },
    { label: "Subscribed on", value: formatDate(subscriber.subscribedAt) },
    { label: "Channel", value: details?.channel ?? "—" },
    {
      label: "Free trial",
      value: details.trialEndsOn
        ? `${Date.parse(details.trialEndsOn) > openedAt ? "Ends" : "Ended"} ${formatDate(details.trialEndsOn)}`
        : "—",
    },
    {
      label: "Next renewal",
      value: subscriber.status === "Unsubscribed"
        ? "No renewal"
        : details?.nextRenewalOn
          ? formatDate(details.nextRenewalOn)
          : "—",
    },
    { label: "Subscription ID", value: details?.subscriptionCode ?? "—" },
  ];

  return (
    <div className="min-w-0 space-y-6">
      <nav aria-label="Breadcrumb" className="text-sm text-muted-foreground">
        <Link href="/subscribers" className="hover:underline">Subscribers</Link>
        <span aria-hidden="true"> / </span>
        <span aria-current="page">{subscriber.maskedPhoneNumber}</span>
      </nav>

      <header className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-3">
          <h1
            id="subscriber-detail-heading"
            tabIndex={-1}
            className="font-heading text-2xl font-bold"
          >
            {subscriber.maskedPhoneNumber}
          </h1>

          <Badge className={statusColors[subscriber.status]}>
            {subscriber.status}
          </Badge>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {backLink}
          {canUnsubscribe && (
            <UnsubscribeDialog
              key={`${subscriber.id}:${subscriber.refundableCharge?.chargeId ?? ""}`}
              subscriber={subscriber}
            />
          )}
        </div>
      </header>

      {!canUnsubscribe && unsubscribeError && (
        <p role="alert" className="rounded-lg border border-destructive/20 bg-destructive/5 p-4 text-sm text-destructive">
          {unsubscribeError}
        </p>
      )}

      {subscriber.status === "Unsubscribed" && subscriber.cancellation && (
        <div
          id="unsubscribe-confirmation"
          role="status"
          tabIndex={-1}
          className="rounded-lg border border-teal-200 bg-teal-50 p-4 text-teal-900"
        >
          <p className="font-semibold">Subscriber unsubscribed.</p>
          {subscriber.cancellation.refundedAmount > 0 && (
            <p className="text-sm">{currency.format(subscriber.cancellation.refundedAmount)} refunded.</p>
          )}

          <Link
            href="/subscribers"
            className="mt-2 inline-block text-sm font-medium underline"
          >
            Back to subscribers
          </Link>
        </div>
    )}

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {stats.map(({ label, value }) => (
          <Card key={label}>
            <CardContent>
              <p className="text-sm text-muted-foreground">{label}</p>
              <p className="mt-1 text-2xl font-bold">{value}</p>
            </CardContent>
          </Card>
        ))}
      </div>

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
        <div className="min-w-0 space-y-6">
          <Card>
            <CardHeader><CardTitle>Subscription</CardTitle></CardHeader>
            <CardContent>
              <dl className="grid gap-4 sm:grid-cols-2">
                {subscriptionFields.map(({ label, value }) => (
                  <div key={label}>
                    <dt className="text-sm text-muted-foreground">{label}</dt>
                    <dd className="mt-1 font-medium">{value}</dd>
                  </div>
                ))}
              </dl>
            </CardContent>
          </Card>

          <Card className="min-w-0">
            <CardHeader><CardTitle>Charge history</CardTitle></CardHeader>
            <CardContent>
              {details?.charges.length ? (
                <Table className="min-w-[500px]">
                  <TableHeader>
                    <TableRow>
                      <TableHead>Date</TableHead>
                      <TableHead>Transaction ID</TableHead>
                      <TableHead className="text-right">Amount</TableHead>
                      <TableHead>Result</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {details.charges.map((charge) => (
                      <TableRow key={charge.chargeId}>
                        <TableCell>{formatDate(charge.date)}</TableCell>
                        <TableCell className="font-mono">{charge.transactionId ?? "—"}</TableCell>
                        <TableCell className="text-right">{currency.format(charge.amount)}</TableCell>
                        <TableCell>
                          <Badge variant="secondary">{charge.result}</Badge>
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              ) : (
                <p className="text-sm text-muted-foreground">No charge history available.</p>
              )}
            </CardContent>
          </Card>
        </div>

        <Card>
          <CardHeader><CardTitle>Activity</CardTitle></CardHeader>
          <CardContent>
            {activity.length ? (
              <ol className="space-y-4">
                {activity.map((event) => (
                  <li key={`${event.occurredAt}-${event.title}`} className="border-l-2 border-teal-600 pl-3">
                    <p className="text-sm font-medium">{event.title}</p>
                    <time dateTime={event.occurredAt} className="text-xs text-muted-foreground">
                      {formatDate(event.occurredAt)}, {event.occurredAt.slice(11, 16)}
                    </time>
                  </li>
                ))}
              </ol>
            ) : (
              <p className="text-sm text-muted-foreground">No activity available.</p>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  );
}
