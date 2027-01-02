import { NextResponse, type NextRequest } from "next/server";
import { clearSession } from "@/lib/session";

/** Where a page sends the browser when the API says the session has ended. */
export async function GET(request: NextRequest) {
  await clearSession();
  return NextResponse.redirect(new URL("/sign-in?reason=expired", request.url));
}
