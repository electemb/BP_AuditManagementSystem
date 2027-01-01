import type { Metadata, Viewport } from "next";
import { Toasts } from "@/components/overlay";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: "Audit CRM", template: "%s | Audit CRM" },
  description: "Blue Planet Assurance audit management.",
  robots: { index: false, follow: false },
  icons: { icon: "/mark.svg" },
};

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
