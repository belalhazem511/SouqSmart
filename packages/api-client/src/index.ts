import type { ApiHealthResponse } from "@souq-smart/types";

export type ApiRequestOptions = RequestInit;

export class ApiClientError extends Error {
  constructor(
    readonly status: number,
    readonly details: unknown,
  ) {
    super(`API request failed with status ${status}`);
    this.name = "ApiClientError";
  }
}

export interface ApiClient {
  request<TResponse>(path: string, options?: ApiRequestOptions): Promise<TResponse>;
  getHealth(): Promise<ApiHealthResponse>;
}

export function createApiClient(baseUrl: string): ApiClient {
  const normalizedBaseUrl = baseUrl.replace(/\/+$/, "");

  async function request<TResponse>(
    path: string,
    options: ApiRequestOptions = {},
  ): Promise<TResponse> {
    const normalizedPath = path.replace(/^\/+/, "");
    const url = normalizedBaseUrl
      ? `${normalizedBaseUrl}/${normalizedPath}`
      : `/${normalizedPath}`;

    const headers = new Headers(options.headers);

    if (!headers.has("Accept")) {
      headers.set("Accept", "application/json");
    }

    const response = await fetch(url, { ...options, headers });
    const contentType = response.headers.get("content-type") ?? "";
    let payload: unknown = undefined;

    if (response.status !== 204) {
      payload = contentType.includes("json")
        ? await response.json()
        : await response.text();
    }

    if (!response.ok) {
      throw new ApiClientError(response.status, payload);
    }

    return payload as TResponse;
  }

  return {
    request,
    getHealth: () => request<ApiHealthResponse>("health"),
  };
}
