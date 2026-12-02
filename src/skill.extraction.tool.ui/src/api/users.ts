import type {
  CvExtractionResponse,
  PagedResponse,
  UserDto,
  UserFormValues,
  UserSkill
} from "../models/users";
import { apiFetch } from "./http";

export interface ListUsersQuery {
  pageSize: number;
  cursor?: string | null;
  search?: string;
  skill?: string;
}

/** A user together with the ETag to send as If-Match when updating it. */
export interface VersionedUser {
  user: UserDto;
  etag: string;
}

const jsonInit = (method: string, body: unknown, headers: Record<string, string> = {}): RequestInit => ({
  method,
  headers: { "Content-Type": "application/json", ...headers },
  body: JSON.stringify(body)
});

const normalizeSkills = (skills: unknown): UserSkill[] =>
  Array.isArray(skills)
    ? skills.map((skill: Partial<UserSkill>) => ({
        name: skill.name ?? "",
        source: skill.source === "CvExtraction" ? "CvExtraction" : "Manual",
        confidence: typeof skill.confidence === "number" ? skill.confidence : null
      }))
    : [];

const normalizeUser = (user: UserDto): UserDto => ({ ...user, skills: normalizeSkills(user.skills) });

/** Same format the API uses for ETags: the version GUID without dashes, quoted. */
const etagFromVersion = (version: string) => `"${version.replace(/-/g, "").toLowerCase()}"`;

const readVersionedUser = async (response: Response): Promise<VersionedUser> => {
  const user = normalizeUser((await response.json()) as UserDto);
  // Prefer the header; fall back to the body in case a proxy or CORS setup drops it.
  return { user, etag: response.headers.get("ETag") ?? etagFromVersion(user.version) };
};

const toRequestBody = (values: UserFormValues) => ({
  email: values.email,
  firstName: values.firstName,
  lastName: values.lastName,
  skills: values.skills.map((skill) => ({
    name: skill.name,
    source: skill.source,
    confidence: skill.confidence
  }))
});

export const listUsers = async (query: ListUsersQuery, signal?: AbortSignal): Promise<PagedResponse<UserDto>> => {
  const params = new URLSearchParams({ pageSize: String(query.pageSize) });
  if (query.cursor) params.set("cursor", query.cursor);
  if (query.search?.trim()) params.set("search", query.search.trim());
  if (query.skill?.trim()) params.set("skill", query.skill.trim());

  const response = await apiFetch(`/users?${params}`, { signal });
  const page = (await response.json()) as PagedResponse<UserDto>;

  return {
    items: Array.isArray(page.items) ? page.items.map(normalizeUser) : [],
    nextCursor: page.nextCursor ?? null
  };
};

export const getUser = async (id: string): Promise<VersionedUser> =>
  readVersionedUser(await apiFetch(`/users/${encodeURIComponent(id)}`));

export const createUser = async (values: UserFormValues): Promise<VersionedUser> =>
  readVersionedUser(await apiFetch("/users", jsonInit("POST", toRequestBody(values))));

export const updateUser = async (id: string, values: UserFormValues, etag: string): Promise<VersionedUser> =>
  readVersionedUser(
    await apiFetch(`/users/${encodeURIComponent(id)}`, jsonInit("PUT", toRequestBody(values), { "If-Match": etag }))
  );

export const deleteUser = async (id: string): Promise<void> => {
  await apiFetch(`/users/${encodeURIComponent(id)}`, { method: "DELETE" });
};

export const extractCv = async (file: File): Promise<CvExtractionResponse> => {
  const form = new FormData();
  form.append("file", file);

  const response = await apiFetch("/cv-extractions", { method: "POST", body: form });
  const payload = (await response.json()) as CvExtractionResponse;

  return {
    ...payload,
    skills: Array.isArray(payload.skills)
      ? payload.skills.map((skill) => ({
          name: skill.name,
          confidence: typeof skill.confidence === "number" ? skill.confidence : null
        }))
      : []
  };
};
