import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { staffRoles, type StaffRole } from "@/types/staff";

export function StaffRoleField({ id, label, value, onChange, disabled, error }: {
  id: string;
  label: string;
  value: StaffRole | "";
  onChange: (role: StaffRole) => void;
  disabled?: boolean;
  error?: string;
}) {
  return (
    <div className="grid gap-2">
      <Label htmlFor={id}>{label}</Label>
      <Select value={value} disabled={disabled} required onValueChange={(value) => {
        const role = staffRoles.find((role) => role === value);
        if (role) onChange(role);
      }}>
        <SelectTrigger
          id={id}
          className="w-full data-[size=default]:h-11"
          aria-invalid={Boolean(error)}
          aria-describedby={error ? id + "-error" : undefined}
        >
          <SelectValue placeholder="Choose a role" />
        </SelectTrigger>
        <SelectContent>
          {staffRoles.map((role) => <SelectItem key={role} value={role}>{role}</SelectItem>)}
        </SelectContent>
      </Select>
      {error && <p id={id + "-error"} role="alert" className="text-sm text-destructive">{error}</p>}
    </div>
  );
}
