"use client";

import { useRef } from "react";
import { useRouter } from "next/navigation";
import { useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";

import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import {
  Form,
  FormControl,
  FormField,
  FormItem,
  FormLabel,
  FormMessage,
} from "@/components/ui/form";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { CheckoutNote } from "@/components/checkout/CheckoutNote";
import { CheckoutSteps } from "@/components/checkout/CheckoutSteps";
import { useCheckout } from "@/components/checkout/CheckoutFrame";
import {
  CheckoutApiError, checkoutErrorMessage, checkoutRoutes, formatCheckoutPrice, startCheckout,
  type CheckoutOffer, type StartCheckout,
} from "@/lib/api/checkout";

const schema = z.object({
  countryCode: z.string().min(1, "Choose a country."),
  number: z.string().max(32).refine(
    (value) => /^[0-9 ()-]+$/.test(value) && /^\d{7,10}$/.test(value.replace(/[ ()-]/g, "")),
    "Enter your national mobile number.",
  ),
  consent: z.boolean().refine(Boolean, "Please accept the terms to continue."),
});

type MobileValues = z.infer<typeof schema>;

export default function MobileNumberPage() {
  const { stage, refresh } = useCheckout();
  return stage.kind === "offer" ? <MobileNumberForm offer={stage.data} refresh={refresh} /> : null;
}

function MobileNumberForm({ offer, refresh }: { offer: CheckoutOffer; refresh: () => void }) {
  const router = useRouter();
  const intent = useRef<{ body: StartCheckout; key: string } | null>(null);

  const form = useForm<MobileValues>({
    resolver: zodResolver(schema),
    defaultValues: { countryCode: offer.billingOptions[0]?.countryCode ?? "", number: "", consent: false },
  });

  const countryCode = useWatch({ control: form.control, name: "countryCode" });
  const country = offer.billingOptions.find((item) => item.countryCode === countryCode);
  const price = formatCheckoutPrice(offer);
  const error = form.formState.errors.root?.server;
  const busy = form.formState.isSubmitting;

  async function sendCode(values: MobileValues) {
    if (!country || country.countryCode !== values.countryCode) return;
    const body = {
      serviceId: offer.serviceId,
      offerVersion: offer.offerVersion,
      termsVersion: offer.termsVersion,
      countryCode: values.countryCode,
      nationalNumber: values.number.trim(),
      acceptedTerms: values.consent,
    };
    const previous = intent.current;
    const key = previous?.body.countryCode === body.countryCode
      && previous.body.nationalNumber === body.nationalNumber ? previous.key : crypto.randomUUID();
    intent.current = { body, key };
    try {
      await startCheckout(body, key);
      router.push(checkoutRoutes.verify);
    } catch (error) {
      if (error instanceof CheckoutApiError && error.code === "request_conflict") {
        refresh();
      } else if (error instanceof CheckoutApiError && error.code === "invalid_phone") {
        form.setError("number", { message: error.message }, { shouldFocus: true });
      } else {
        form.setError("root.server", {
          type: error instanceof CheckoutApiError ? error.code ?? "error" : "error",
          message: checkoutErrorMessage(error),
        });
      }
    }
  }

  return (
    <>
      <CheckoutSteps step={1} />

      <div>
        <h2>Subscribe with your mobile number</h2>
        <p className="co-description">
          We’ll send a one-time code by SMS to confirm it’s you.
        </p>
      </div>

      <Form {...form}>
        <form
          onSubmit={(event) => void form.handleSubmit(sendCode)(event)}
          className="co-form"
          noValidate
        >
          <div>
            <label className="co-label" htmlFor="checkout-phone">
              Mobile number
            </label>

            <div className="co-phone-fields">
              <FormField
                control={form.control}
                name="countryCode"
                render={({ field }) => (
                  <FormItem>
                    <Select value={field.value} onValueChange={field.onChange} disabled={busy || !offer.billingOptions.length}>
                      <FormControl>
                        <SelectTrigger
                          className="co-input"
                          aria-label="Country calling code"
                        >
                          <SelectValue placeholder="Choose a country" />
                        </SelectTrigger>
                      </FormControl>
                      <SelectContent>
                        {offer.billingOptions.map((item) => (
                          <SelectItem key={item.countryCode} value={item.countryCode}>
                            {item.countryName} {item.dialCode}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </FormItem>
                )}
              />

              <Input
                id="checkout-phone"
                type="tel"
                inputMode="numeric"
                autoComplete="tel-national"
                className="co-input"
                maxLength={32}
                readOnly={busy}
                {...form.register("number")}
                aria-invalid={!!form.formState.errors.number}
                aria-describedby="checkout-phone-help"
              />
            </div>

            <div id="checkout-phone-help" className="co-help">
              {country && <>Your operator: <strong>{country.name}</strong></>}
              {!offer.billingOptions.length && <p role="alert">This offer has no available billing operators.</p>}
              {form.formState.errors.number && (
                <p role="alert" className="co-error">
                  {form.formState.errors.number.message}
                </p>
              )}
            </div>
          </div>

          <FormField
            control={form.control}
            name="consent"
            render={({ field }) => (
              <FormItem>
                <div className="co-agree">
                  <FormControl>
                    <Checkbox
                      checked={field.value}
                      disabled={busy}
                      onCheckedChange={(value) => field.onChange(value === true)}
                      ref={field.ref}
                    />
                  </FormControl>
                  <div>
                    <FormLabel>
                      I agree to be charged <strong>{price.amount} per {price.period}</strong>{" "}
                      {offer.trialDays > 0 ? `after the ${offer.trialDays}-day free trial` : "from activation"}{" "}
                      until I cancel, and to the
                      <span className="sr-only"> terms</span>
                    </FormLabel>{" "}
                    <CheckoutNote kind="Terms" terms={offer} lowercase />.
                  </div>
                </div>
                <FormMessage className="co-error" />
              </FormItem>
            )}
          />

          {error && <p role="alert" className="co-error">{error.message}</p>}
          {error?.type === "offer_changed" || error?.type === "offer_unavailable" ? (
            <Button type="button" className="co-primary" onClick={refresh}>Refresh offer</Button>
          ) : (
            <Button type="submit" className="co-primary" disabled={busy || !country}>
              {busy ? "Sending code…" : "Send code"}
            </Button>
          )}
        </form>
      </Form>

      <p className="co-fine">
        No credit card needed. Standard SMS rates may apply.
      </p>
    </>
  );
}
