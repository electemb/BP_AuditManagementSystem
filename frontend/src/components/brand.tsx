import Link from "next/link";
import { getBranding, logoSrc } from "@/lib/branding";

/** The logo and the application's name, as the organisation set them. */
export async function Brand({ href, sub }: { href: string; sub?: string }) {
  const branding = await getBranding();
  return (
    <Link className="brand" href={href}>
      {/* eslint-disable-next-line @next/next/no-img-element -- a small logo served by this application, nothing to optimise */}
      <img src={logoSrc(branding)} alt="" width={36} height={36} style={{ flex: "none", objectFit: "contain" }} />
      <span>
        {branding.appName}
        <small>{sub ?? branding.organisationName}</small>
      </span>
    </Link>
  );
}
