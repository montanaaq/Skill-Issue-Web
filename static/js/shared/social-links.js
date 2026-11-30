export function isValidSocialLink(value) {
    try {
        const url = new URL(value);
        return (
            value.length <= 500 &&
            url.protocol === "https:" &&
            Boolean(url.hostname) &&
            !url.port &&
            !url.username &&
            !url.password
        );
    } catch {
        return false;
    }
}
