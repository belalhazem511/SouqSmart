import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

export default function proxy(request: NextRequest) {
  // These portals contain preview-only records and have no backend session or RBAC.
  // Prevent accidental public production deployment by default.
  if (process.env.NODE_ENV === "production" && process.env.SOUQ_ALLOW_PUBLIC_PREVIEW !== "1") {
    return new NextResponse("Portal unavailable: secure backend authentication and authorization are not connected.", {
      status: 503,
      headers: { "Cache-Control": "no-store", "Content-Type": "text/plain; charset=utf-8" },
    });
  }
  if (request.nextUrl.pathname === "/") {
    return NextResponse.redirect(new URL("/en", request.url));
  }
  return NextResponse.next();
}

export const config = {
  matcher: ["/", "/en/:path*", "/ar/:path*"],
};
