"use client";

import {
 AlertDialog,
 AlertDialogCancel,
 AlertDialogContent,
 AlertDialogDescription,
 AlertDialogFooter,
 AlertDialogHeader,
 AlertDialogTitle,
 AlertDialogTrigger,
} from "@/components/ui/alert-dialog";
import { formatCheckoutPrice, type CheckoutOffer } from "@/lib/api/checkout";

export function CheckoutNote({
 kind,
 lowercase = false,
 terms,
}: {
 kind: "Terms" | "Privacy";
 lowercase?: boolean;
 terms?: Pick<CheckoutOffer, "price" | "currency" | "cycle" | "trialDays">;
}) {
 const price = terms ? formatCheckoutPrice(terms) : null;
 return (
   <AlertDialog>
     <AlertDialogTrigger asChild>
       <button type="button" className="co-link">
         {lowercase ? kind.toLowerCase() : kind}
       </button>
     </AlertDialogTrigger>

     <AlertDialogContent>
       <AlertDialogHeader>
         <AlertDialogTitle>{kind}</AlertDialogTitle>
         <AlertDialogDescription>
           {kind === "Terms"
             ? terms && price
               ? `Your mobile account is charged ${price.amount} per ${price.period}${terms.trialDays > 0
                 ? ` after the ${terms.trialDays}-day free trial` : " from activation"} until you cancel.`
               : "The available price and trial terms appear on the mobile number step."
             : "We use your mobile number to send a verification code and manage carrier billing. A checkout cookie lets this browser resume verification and view the receipt."}
         </AlertDialogDescription>
       </AlertDialogHeader>

       <AlertDialogFooter>
         <AlertDialogCancel>Close</AlertDialogCancel>
       </AlertDialogFooter>
     </AlertDialogContent>
   </AlertDialog>
 );
}
