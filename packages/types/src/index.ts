/**
 * Public response contract for GET /api/v1/health.
 */
export interface ApiHealthResponse {
  status: "ok";
}

/**
 * Successful response contract for GET /api/v1/health/ready.
 */
export interface ApiReadinessResponse {
  status: "ready";
  checks: {
    database: "connected";
  };
}

/**
 * Error response contract returned with HTTP 503 when readiness checks fail.
 */
export interface ApiReadinessErrorResponse {
  status: "not_ready";
  checks: {
    database: "disconnected";
  };
}
