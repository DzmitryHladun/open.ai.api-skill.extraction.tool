import { computed, onMounted, reactive, ref, type Ref } from "vue";
import * as api from "../api/users";
import { ApiError, errorMessage, isAbortError } from "../api/http";
import { MAX_CV_SIZE_BYTES, type UserDto, type UserFilters, type UserFormValues } from "../models/users";

export const PAGE_SIZE = 10;

const withFlag = async <T>(flag: Ref<boolean>, action: () => Promise<T>): Promise<T> => {
  flag.value = true;
  try {
    return await action();
  } finally {
    flag.value = false;
  }
};

/**
 * Users list with server-side keyset paging and filtering, plus the user actions.
 * Actions throw ApiError (or Error) with a user-facing message; the caller decides where to show it.
 */
export const useUsers = () => {
  const users = ref<UserDto[]>([]);
  const loading = ref(false);
  const error = ref<string | null>(null);
  const filters = reactive<UserFilters>({ search: "", skill: "" });

  // Cursor used to load each visited page; the last entry is the current page. The API only
  // returns "next" cursors, so this stack is what makes "Previous" possible.
  const pageCursors = ref<(string | null)[]>([null]);
  const nextCursor = ref<string | null>(null);

  const pageNumber = computed(() => pageCursors.value.length);
  const hasPrevious = computed(() => pageCursors.value.length > 1);
  const hasNext = computed(() => nextCursor.value !== null);

  const saving = ref(false);
  const deleting = ref(false);
  const extracting = ref(false);
  const loadingUser = ref(false);

  let controller: AbortController | null = null;

  const load = async (): Promise<void> => {
    controller?.abort();
    const current = new AbortController();
    controller = current;

    loading.value = true;
    error.value = null;
    let stepBack = false;

    try {
      const page = await api.listUsers(
        {
          pageSize: PAGE_SIZE,
          cursor: pageCursors.value[pageCursors.value.length - 1],
          search: filters.search,
          skill: filters.skill
        },
        current.signal
      );

      // Deleting the last users on a page can leave it empty; show the previous page instead.
      stepBack = page.items.length === 0 && pageCursors.value.length > 1;
      users.value = page.items;
      nextCursor.value = page.nextCursor;
    } catch (err) {
      if (isAbortError(err)) {
        return;
      }

      error.value = errorMessage(err, "Failed to load users.");
      users.value = [];
      nextCursor.value = null;
    } finally {
      if (controller === current) {
        loading.value = false;
      }
    }

    if (stepBack) {
      pageCursors.value = pageCursors.value.slice(0, -1);
      await load();
    }
  };

  const nextPage = async () => {
    if (nextCursor.value) {
      pageCursors.value = [...pageCursors.value, nextCursor.value];
      await load();
    }
  };

  const previousPage = async () => {
    if (hasPrevious.value) {
      pageCursors.value = pageCursors.value.slice(0, -1);
      await load();
    }
  };

  const applyFilters = async (next: UserFilters) => {
    filters.search = next.search;
    filters.skill = next.skill;
    pageCursors.value = [null];
    await load();
  };

  onMounted(load);

  const createUser = (values: UserFormValues) =>
    withFlag(saving, async () => {
      const created = await api.createUser(values);
      await load();
      return created;
    });

  /** Fresh copy plus ETag, so edits start from the latest version. */
  const loadUserForEdit = (id: string) => withFlag(loadingUser, () => api.getUser(id));

  const updateUser = (id: string, values: UserFormValues, etag: string) =>
    withFlag(saving, async () => {
      const updated = await api.updateUser(id, values, etag);
      await load();
      return updated;
    });

  const deleteUser = (id: string) =>
    withFlag(deleting, async () => {
      try {
        await api.deleteUser(id);
      } catch (err) {
        // Already gone: the outcome the user wanted.
        if (!(err instanceof ApiError && err.status === 404)) {
          throw err;
        }
      }

      await load();
    });

  const extractCv = (file: File) => {
    if (!file.name.toLowerCase().endsWith(".pdf")) {
      return Promise.reject(new Error("Only PDF files are supported."));
    }

    if (file.size > MAX_CV_SIZE_BYTES) {
      return Promise.reject(new Error("File size must be 5 MB or less."));
    }

    return withFlag(extracting, () => api.extractCv(file));
  };

  return {
    users,
    loading,
    error,
    filters,
    pageNumber,
    hasPrevious,
    hasNext,
    refresh: load,
    nextPage,
    previousPage,
    applyFilters,
    saving,
    deleting,
    extracting,
    loadingUser,
    createUser,
    loadUserForEdit,
    updateUser,
    deleteUser,
    extractCv
  };
};
