"use client";

import { Overlay, useToast } from "@/components/overlay";
import { Button, Note } from "@/components/ui";
import { clientLink } from "../quotations/quotation-model";

/** Shows the signing link once, ready to copy. Only its fingerprint is stored, so it cannot be shown again. */
export function ClientLinkBox({ number, token, onClose }: { number: string; token: string; onClose: () => void }) {
  const toast = useToast();
  const url = clientLink(token);
  return (
    <Overlay
      title={`Signing link for ${number}`}
      description="The client opens it without an account, reads the agreement and signs. It works for 30 days."
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Done</Button>
          <Button
            kind="p"
            icon="copy"
            onClick={async () => {
              try {
                await navigator.clipboard.writeText(url);
                toast("Link copied");
              } catch {
                toast("The link could not be copied. Select it and copy it by hand.", true);
              }
            }}
          >
            Copy link
          </Button>
        </>
      }
    >
      <div className="bd">
        <div className="stack">
          <Note>Email from this application is not set up yet. Copy the link and send it to the client yourself. It cannot be shown again.</Note>
          <div className="f s12">
            <label htmlFor="agreement-link">Signing link</label>
            <input id="agreement-link" className="in" readOnly value={url} onFocus={(event) => event.target.select()} />
          </div>
        </div>
      </div>
    </Overlay>
  );
}
