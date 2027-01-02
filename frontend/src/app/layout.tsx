import type { Metadata, Viewport } from "next";
import { Toasts } from "@/components/overlay";
import { getBranding } from "@/lib/branding";
import "./globals.css";

/** The browser tab carries the application name the organisation chose. */
export async function generateMetadata(): Promise<Metadata> {
  const branding = await getBranding();
  return {
    title: { default: branding.appName, template: `%s | ${branding.appName}` },
    description: `${branding.organisationName} audit management.`,
    robots: { index: false, follow: false },
    icons: { icon: "/mark.svg" },
  };
}

export const viewport: Viewport = { width: "device-width", initialScale: 1 };

// Applies the saved theme before the first paint, so a dark-theme user never sees a light flash.
const THEME_SCRIPT =
  "try{var t=localStorage.getItem('acrm-theme');if(t==='dark'||t==='light')document.documentElement.dataset.theme=t}catch(e){}";

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en" data-theme="light" suppressHydrationWarning>
      <head>
        <script dangerouslySetInnerHTML={{ __html: THEME_SCRIPT }} />
      </head>
      <body>
        <Toasts>{children}</Toasts>
      </body>
    </html>
  );
}
