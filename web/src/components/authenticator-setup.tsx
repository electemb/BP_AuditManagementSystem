import QRCode from "qrcode";
import type { MfaSetup } from "@/lib/types";

/** The QR code and the key to type by hand, for adding the account to an authenticator app. */
export async function AuthenticatorSetup({ setup }: { setup: MfaSetup }) {
  const svg = await QRCode.toString(setup.authenticatorUri, { type: "svg", margin: 1, width: 184 });

  return (
    <ol className="stack">
      <li className="stack t">
        <p>
          <b className="strong">1.</b> Scan this code with an authenticator app such as Google Authenticator or Microsoft
          Authenticator.
        </p>
        <div className="qr">
          <div role="img" aria-label="QR code for your authenticator app" dangerouslySetInnerHTML={{ __html: svg }} />
        </div>
        <p className="soft">
          Cannot scan it? Enter this key in the app instead: <span className="key">{setup.sharedKey}</span>
        </p>
      </li>
      <li>
        <b className="strong">2.</b> Enter the 6-digit code the app shows.
      </li>
    </ol>
  );
}
