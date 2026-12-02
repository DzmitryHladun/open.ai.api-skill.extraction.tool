export type SkillSource = "Manual" | "CvExtraction";

export interface UserSkill {
  name: string;
  source: SkillSource;
  /** 0..1, set for skills extracted from a CV. */
  confidence: number | null;
}

export interface UserDto {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  skills: UserSkill[];
  createdAtUtc: string;
  updatedAtUtc: string;
  /** Concurrency token; sent back as If-Match when updating. */
  version: string;
}

export interface PagedResponse<T> {
  items: T[];
  /** Pass as `cursor` to get the next page; null on the last page. */
  nextCursor: string | null;
}

export interface ExtractedSkill {
  name: string;
  confidence: number | null;
}

export interface CvExtractionResponse {
  email: string;
  firstName: string;
  lastName: string;
  skills: ExtractedSkill[];
}

export interface UserFormValues {
  email: string;
  firstName: string;
  lastName: string;
  skills: UserSkill[];
}

export interface UserFilters {
  search: string;
  skill: string;
}

/** Mirrors the API's limit, so oversized files are rejected before uploading. */
export const MAX_CV_SIZE_BYTES = 5 * 1024 * 1024;
