import type { Metadata } from "next";
import Link from "next/link";
import { ActionForm, Field } from "@/components/form";
import { requestPasswordReset } from "../actions";

export const metadata: Metadata = { title: "Reset password" };

export default function ForgotPasswordPage() {
  return (
    <ActionForm
      action={requestPasswordReset}
      submitLabel="Send reset link"
      head={
        <div>
          <h1>Reset your password</h1>
          <p className="soft">We send a link to your work email.</p>
        </div>
      }
      footer={<Link href="/sign-in">Back to sign in</Link>}
    >
      <Field name="email" label="Work email" type="email" autoComplete="username" inputMode="email" placeholder="name@company.com" autoFocus required />
    </ActionForm>
  );
}
