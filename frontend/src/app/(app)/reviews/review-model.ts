import type { ReviewStatus } from "@/lib/scheduling-types";

export const REVIEW_LABELS: Record<ReviewStatus, string> = { InReview: "In review", Returned: "Returned", Approved: "Approved" };
