import Image from "next/image";
import { Icon } from "@/components/ui";

/** The frame for pages a client opens from a link we sent them. They have no account and see no menu. */
export default function ClientLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="cl">
      <header>
        <div className="row">
          <Image
            src="/logo-full.png"
            alt="Blue Planet Assurance. Social, Technical, Environment"
            width={560}
            height={403}
            priority
            style={{ display: "block", flex: "none", height: "auto", width: 120, background: "#fff", borderRadius: 8, padding: 6, boxSizing: "border-box" }}
          />
          <span className="sp" />
          <span className="muted small row">
            <Icon name="lock" className="s" />
            Private link
          </span>
        </div>
      </header>
      <main id="main">{children}</main>
      <footer>This link is for you only. If you have a question, reply to the person who sent it to you.</footer>
    </div>
  );
}
