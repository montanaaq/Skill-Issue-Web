import { ROUTES } from "@shared/constants/routes.js";
import { api } from "./client.js";

export async function getAdminCatalog() {
    const { data } = await api.get(ROUTES.api.adminCatalog);
    return data;
}

export function setCatalogItemActive(kind, id, isActive) {
    return api.post(ROUTES.api.adminCatalogItem(kind, id), { isActive });
}
