import { ROUTES } from "@shared/constants/routes.js";
import { HttpClient } from "@shared/http.js";

export const api = new HttpClient({ baseURL: ROUTES.api.baseURL });
