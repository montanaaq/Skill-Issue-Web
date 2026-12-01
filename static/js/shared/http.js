import { ERROR_MESSAGES } from "./constants/error-messages.js";

export class HttpError extends Error {
    constructor(status, body) {
        super(typeof body?.message === "string" ? body.message : ERROR_MESSAGES.requestFailed);
        this.name = "HttpError";
        this.status = status;
        this.body = body;
    }
}

export class HttpClient {
    constructor({ baseURL }) {
        this.baseURL = baseURL;
    }

    get(path, { signal } = {}) {
        return this.request({ method: "GET", url: path, signal });
    }

    post(path, data, { signal } = {}) {
        return this.request({ method: "POST", url: path, data, signal });
    }

    async request({ method, url, data, signal }) {
        const options = {
            method,
            credentials: "same-origin",
            cache: "no-store",
            signal,
        };

        if (data !== undefined) {
            options.headers = { "Content-Type": "application/json" };
            options.body = JSON.stringify(data);
        }

        let response;
        try {
            response = await fetch(`${this.baseURL}${url}`, options);
        } catch (cause) {
            if (signal?.aborted) {
                throw cause;
            }
            throw new Error(ERROR_MESSAGES.connectionFailed, { cause });
        }

        let responseBody = null;
        if (response.status !== 204) {
            try {
                responseBody = await response.json();
            } catch (cause) {
                if (signal?.aborted) {
                    throw cause;
                }
                throw new Error(ERROR_MESSAGES.requestFailed, { cause });
            }
        }

        if (!response.ok) {
            throw new HttpError(response.status, responseBody);
        }

        return { data: responseBody, status: response.status, headers: response.headers };
    }
}
