"use client";

import { Overlay, useToast } from "./overlay";
import { Button, Note } from "./ui";

/** Shows a client's private link once, ready to copy. Only its fingerprint is stored, so it cannot be shown again. */
export function LinkBox({ title, description, label, url, onClose }: { title: string; description: string; label: string; url: string; onClose: () => void }) {
  const toast = useToast();
  return (
    <Overlay
      title={title}
      description={description}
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
            <label htmlFor="client-link">{label}</label>
            <input id="client-link" className="in" readOnly value={url} onFocus={(event) => event.target.select()} />
          </div>
        </div>
      </div>
    </Overlay>
  );
}
