"use client";

import { LinkBox } from "@/components/link-box";
import { clientLink } from "../quotations/quotation-model";

/** The signing link of an agreement, shown once. */
export function ClientLinkBox({ number, token, onClose }: { number: string; token: string; onClose: () => void }) {
  return (
    <LinkBox
      title={`Signing link for ${number}`}
      description="The client opens it without an account, reads the agreement and signs. It works for 30 days."
      label="Signing link"
      url={clientLink(token)}
      onClose={onClose}
    />
  );
}
