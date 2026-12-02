<template>
  <section class="home">
    <div class="home-status">
      <div class="home-actions">
        <button class="home-refresh" type="button" :disabled="loading" @click="refresh">
          Refresh
        </button>
        <div class="home-create-group" @mouseleave="closeCreateMenu">
          <button
            class="home-create"
            type="button"
            :aria-expanded="isCreateMenuOpen"
            aria-controls="create-user-menu"
            @click="toggleCreateMenu"
          >
            Create ▾
          </button>
          <div v-if="isCreateMenuOpen" id="create-user-menu" class="home-create-menu">
            <button type="button" @click="openCreateModal">Manually</button>
            <button type="button" :disabled="extracting" @click="triggerCvUpload">
              {{ extracting ? "Reading CV..." : "From CV" }}
            </button>
          </div>
          <input
            ref="cvInput"
            type="file"
            class="home-create-input"
            accept=".pdf,application/pdf"
            @change="handleCvSelected"
          />
        </div>
        <button
          class="home-update"
          type="button"
          :disabled="!selectedUser || loadingUser"
          @click="openUpdateModal"
        >
          Update
        </button>
        <button
          class="home-delete"
          type="button"
          :disabled="!selectedUser || deleting"
          @click="handleDelete"
        >
          {{ deleting ? "Deleting..." : "Delete" }}
        </button>
      </div>
    </div>

    <div v-if="isBusy" class="home-spinner-overlay" aria-label="Loading">
      <div class="home-spinner" aria-hidden="true">
        <div v-for="n in 9" :key="n"></div>
      </div>
    </div>

    <div v-if="toasts.length" class="home-toast-stack" role="status" aria-live="polite">
      <div
        v-for="toast in toasts"
        :key="toast.id"
        class="home-toast"
        :class="{ 'home-toast--success': toast.kind === 'success' }"
      >
        <span>{{ toast.message }}</span>
        <button type="button" class="home-toast__close" aria-label="Close" @click="dismissToast(toast.id)">
          x
        </button>
      </div>
    </div>

    <UsersTable
      :users="users"
      :selected-user-id="selectedUser?.id"
      :loading="loading"
      :page-number="pageNumber"
      :has-previous="hasPrevious"
      :has-next="hasNext"
      @select="selectUser"
      @previous="previousPage"
      @next="nextPage"
      @filter="applyFilters"
    />

    <UserModal
      :open="isModalOpen"
      :loading="saving"
      :error="modalError"
      :mode="modalMode"
      :initial-value="modalInitialValue"
      @close="closeModal"
      @submit="handleSubmit"
    />
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from "vue";
import { ApiError, errorMessage } from "../api/http";
import type { VersionedUser } from "../api/users";
import UserModal from "../components/users/UserModal.vue";
import UsersTable from "../components/users/UsersTable.vue";
import { useUsers } from "../composables/useUsers";
import type { UserDto, UserFormValues } from "../models/users";

const SUCCESS_TOAST_MS = 4000;

const {
  users,
  loading,
  error,
  pageNumber,
  hasPrevious,
  hasNext,
  refresh,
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
} = useUsers();

const isModalOpen = ref(false);
const modalMode = ref<"create" | "update">("create");
const modalError = ref<string | null>(null);
const selectedUser = ref<UserDto | null>(null);
/** The user being edited, with the ETag it was loaded at. */
const editing = ref<VersionedUser | null>(null);
const cvPrefill = ref<UserFormValues | null>(null);
const cvInput = ref<HTMLInputElement | null>(null);
const isCreateMenuOpen = ref(false);

const isBusy = computed(() => loading.value || extracting.value || loadingUser.value);

const modalInitialValue = computed<UserFormValues | null>(() => {
  if (modalMode.value === "create") {
    return cvPrefill.value;
  }

  const user = editing.value?.user;
  return user
    ? { email: user.email, firstName: user.firstName, lastName: user.lastName, skills: user.skills }
    : null;
});

// --- Toasts -----------------------------------------------------------------

type Toast = { id: number; kind: "error" | "success"; message: string };

const toasts = ref<Toast[]>([]);
const toastTimers = new Map<number, ReturnType<typeof setTimeout>>();
let nextToastId = 1;

const dismissToast = (id: number) => {
  clearTimeout(toastTimers.get(id));
  toastTimers.delete(id);
  toasts.value = toasts.value.filter((toast) => toast.id !== id);
};

const notify = (kind: Toast["kind"], message: string) => {
  // Don't stack the same message twice.
  if (toasts.value.some((toast) => toast.kind === kind && toast.message === message)) {
    return;
  }

  const id = nextToastId++;
  toasts.value = [...toasts.value, { id, kind, message }];

  if (kind === "success") {
    toastTimers.set(id, setTimeout(() => dismissToast(id), SUCCESS_TOAST_MS));
  }
};

onBeforeUnmount(() => toastTimers.forEach((timer) => clearTimeout(timer)));

watch(error, (message) => {
  if (message) {
    notify("error", message);
  }
});

const fullName = (user: Pick<UserDto, "firstName" | "lastName">) => `${user.firstName} ${user.lastName}`;

// --- Selection --------------------------------------------------------------

const selectUser = (user: UserDto) => {
  selectedUser.value = user;
};

// Keep the selection in step with the visible page: refresh it, or clear it when it scrolls away.
watch(users, (page) => {
  if (selectedUser.value) {
    selectedUser.value = page.find((user) => user.id === selectedUser.value?.id) ?? null;
  }
});

// --- Create / update ----------------------------------------------------------

const openCreateModal = () => {
  modalMode.value = "create";
  cvPrefill.value = null;
  modalError.value = null;
  isModalOpen.value = true;
  isCreateMenuOpen.value = false;
};

const openUpdateModal = async () => {
  if (!selectedUser.value) {
    return;
  }

  isCreateMenuOpen.value = false;

  try {
    // Load the latest copy so the form and its ETag match what is stored right now.
    editing.value = await loadUserForEdit(selectedUser.value.id);
  } catch (err) {
    notify("error", errorMessage(err, "Failed to load the user."));
    if (err instanceof ApiError && err.status === 404) {
      selectedUser.value = null;
      await refresh();
    }
    return;
  }

  modalMode.value = "update";
  modalError.value = null;
  isModalOpen.value = true;
};

const closeModal = () => {
  isModalOpen.value = false;
  modalError.value = null;
};

const handleSubmit = async (values: UserFormValues) => {
  modalError.value = null;

  try {
    if (modalMode.value === "create") {
      // New users are listed last (oldest first), so the new row may be on a later page.
      const created = await createUser(values);
      closeModal();
      notify("success", `Created ${fullName(created.user)}.`);
      return;
    }

    if (!editing.value) {
      return;
    }

    const updated = await updateUser(editing.value.user.id, values, editing.value.etag);
    editing.value = updated;
    selectedUser.value = updated.user;
    closeModal();
    notify("success", `Saved ${fullName(updated.user)}.`);
  } catch (err) {
    modalError.value = errorMessage(err, "Failed to save the user.");
  }
};

// --- CV extraction ------------------------------------------------------------

const toggleCreateMenu = () => {
  isCreateMenuOpen.value = !isCreateMenuOpen.value;
};

const closeCreateMenu = () => {
  isCreateMenuOpen.value = false;
};

const triggerCvUpload = () => {
  cvInput.value?.click();
};

const handleCvSelected = async (event: Event) => {
  const input = event.target as HTMLInputElement | null;
  const file = input?.files?.[0];
  if (input) {
    input.value = "";
  }

  if (!file) {
    return;
  }

  isCreateMenuOpen.value = false;

  try {
    const extracted = await extractCv(file);
    cvPrefill.value = {
      email: extracted.email,
      firstName: extracted.firstName,
      lastName: extracted.lastName,
      skills: extracted.skills.map((skill) => ({
        name: skill.name,
        source: "CvExtraction",
        confidence: skill.confidence
      }))
    };
    modalMode.value = "create";
    modalError.value = null;
    isModalOpen.value = true;
  } catch (err) {
    notify("error", errorMessage(err, "Failed to read the CV."));
  }
};

// --- Delete -------------------------------------------------------------------

const handleDelete = async () => {
  const user = selectedUser.value;
  if (!user || !window.confirm(`Delete ${fullName(user)}?`)) {
    return;
  }

  try {
    await deleteUser(user.id);
    selectedUser.value = null;
    notify("success", `Deleted ${fullName(user)}.`);
  } catch (err) {
    notify("error", errorMessage(err, "Failed to delete the user."));
  }
};
</script>

<style scoped src="../styles/home-view.css"></style>
