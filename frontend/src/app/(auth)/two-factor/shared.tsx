import { Checkbox } from "@/components/form";
import { plural } from "@/lib/format";

/** Shown only when the administrator allows devices to be remembered. */
export function RememberDevice({ days }: { days: number }) {
  if (days <= 0) {
    return null;
  }
  return (
    <Checkbox
      name="rememberDevice"
      label={`Remember this device for ${plural(days, "day")}`}
      hint="Do not tick this on a shared or public computer."
    />
  );
}
