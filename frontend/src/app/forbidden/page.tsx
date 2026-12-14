import Link from "next/link";
import { StaffAuthCard } from "@/components/auth/StaffAuthCard";
import { Button } from "@/components/ui/button";

export default function ForbiddenPage() {
  return (
    <StaffAuthCard title="Access denied" description="Your staff role does not have permission to open this page.">
      <Button asChild className="h-11"><Link href="/services">Back to Services</Link></Button>
    </StaffAuthCard>
  );
}
