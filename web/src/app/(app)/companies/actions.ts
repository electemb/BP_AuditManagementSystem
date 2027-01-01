"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Company, Contact, KycDocument } from "@/lib/client-types";
import type { RevealResult } from "@/components/data";

export type CompanyInput = {
  legalName: string;
  tradeName: string;
  relationship: string;
  country: string;
  state: string;
  city: string;
  taxId: string;
  website: string;
  ownerId: string;
  status: string;
  dataRegion: string;
  euTransferAllowed: boolean;
};

export type ContactInput = { fullName: string; role: string; phone: string; email: string; consent: boolean };

const path = (id: string, rest = "") => `/companies/${encodeURIComponent(id)}${rest}`;

function refresh(id?: string) {
  revalidatePath("/companies");
  revalidatePath("/facilities");
  if (id) revalidatePath(`/companies/${id}`);
}

export async function saveCompany(id: string | null, input: CompanyInput): Promise<SaveResult<string>> {
  const result = await authedApi<Company>(id ? path(id) : "/companies", {
    method: id ? "PUT" : "POST",
    body: { ...input, ownerId: input.ownerId || null },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data.id);
  return { ok: true, message: id ? "Company saved" : "Company added", data: result.data.id };
}

export async function deleteCompany(id: string): Promise<SaveResult> {
  const result = await authedApi<void>(path(id), { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Company deleted", data: undefined };
}

export async function deactivateCompany(id: string): Promise<SaveResult> {
  const result = await authedApi<void>(path(id, "/deactivate"), { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(id);
  return { ok: true, message: "Company marked as inactive", data: undefined };
}

export async function saveContact(companyId: string, contactId: string | null, input: ContactInput): Promise<SaveResult> {
  const result = await authedApi<Contact>(path(companyId, contactId ? `/contacts/${contactId}` : "/contacts"), {
    method: contactId ? "PUT" : "POST",
    body: input,
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(companyId);
  return { ok: true, message: contactId ? "Contact saved" : "Contact added", data: undefined };
}

export async function deleteContact(companyId: string, contactId: string): Promise<SaveResult> {
  const result = await authedApi<void>(path(companyId, `/contacts/${contactId}`), { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(companyId);
  return { ok: true, message: "Contact deleted", data: undefined };
}

export async function revealContact(companyId: string, contactId: string, field: "phone" | "email", reason: string): Promise<RevealResult> {
  const result = await authedApi<{ value: string }>(path(companyId, `/contacts/${contactId}/reveal`), { method: "POST", body: { field, reason } });
  return result.ok ? { ok: true, value: result.data.value } : { ok: false, message: result.problem.detail };
}

/** The form carries type, number, issuedOn, expiresOn and, when one was chosen, the file. */
export async function saveKycDocument(companyId: string, documentId: string | null, form: FormData): Promise<SaveResult> {
  const result = await authedApi<KycDocument>(path(companyId, documentId ? `/kyc/${documentId}` : "/kyc"), {
    method: documentId ? "PUT" : "POST",
    body: form,
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(companyId);
  return { ok: true, message: documentId ? "Document saved. Operations will verify it again." : "Document uploaded. Operations will verify it.", data: undefined };
}

export async function verifyKycDocument(companyId: string, documentId: string): Promise<SaveResult> {
  const result = await authedApi<KycDocument>(path(companyId, `/kyc/${documentId}/verify`), { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(companyId);
  return { ok: true, message: "Document marked as verified", data: undefined };
}

export async function deleteKycDocument(companyId: string, documentId: string, reason: string): Promise<SaveResult> {
  const result = await authedApi<void>(path(companyId, `/kyc/${documentId}`), { method: "DELETE", body: { reason } });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(companyId);
  return { ok: true, message: "Document deleted", data: undefined };
}

export async function revealKycNumber(companyId: string, documentId: string, reason: string): Promise<RevealResult> {
  const result = await authedApi<{ value: string }>(path(companyId, `/kyc/${documentId}/reveal`), { method: "POST", body: { reason } });
  return result.ok ? { ok: true, value: result.data.value } : { ok: false, message: result.problem.detail };
}
