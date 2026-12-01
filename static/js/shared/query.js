import { ERROR_MESSAGES } from "./constants/error-messages.js";
import { clearError, showError } from "./ui.js";

export function createQuery(callback, options = {}) {
    let controller;
    let hasData = false;
    const query = {
        data: undefined,
        error: undefined,
        isFetching: options.enabled !== false,
        get isLoading() {
            return query.isFetching && !hasData;
        },
        get isRefetching() {
            return query.isFetching && hasData;
        },
        get isError() {
            return query.error !== undefined;
        },
        get isSuccess() {
            return hasData && !query.isError;
        },
        async refetch(...args) {
            controller?.abort();
            const request = new AbortController();
            controller = request;
            query.error = undefined;
            query.isFetching = true;

            try {
                notify();
                const data = await callback({ signal: request.signal }, ...args);
                if (request.signal.aborted) {
                    return;
                }
                options.onSuccess?.(data, ...args);
                if (request.signal.aborted) {
                    return;
                }
                query.data = data;
                hasData = true;
                return data;
            } catch (cause) {
                if (request.signal.aborted) {
                    return;
                }
                query.error = cause;
                options.onError?.(cause, ...args);
            } finally {
                if (!request.signal.aborted) {
                    query.isFetching = false;
                    notify();
                }
            }
        },
        abort() {
            controller ??= new AbortController();
            controller.abort();
            query.isFetching = false;
            notify();
        },
    };

    function notify() {
        const { loading, error, retry } = options.elements ?? {};
        if (loading) {
            loading.hidden = !query.isFetching;
        }
        if (error) {
            if (query.isError) {
                showError(
                    error,
                    query.error?.message || ERROR_MESSAGES.requestFailed,
                );
            } else {
                clearError(error);
            }
        }
        if (retry) {
            retry.hidden = !query.isError;
        }
        options.onChange?.(query);
    }

    options.elements?.retry?.addEventListener("click", () => query.refetch());
    if (options.enabled !== false) {
        queueMicrotask(() => {
            if (!controller) {
                query.refetch();
            }
        });
    }
    return query;
}
