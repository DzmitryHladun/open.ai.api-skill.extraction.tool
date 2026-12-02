<template>
  <div v-if="open" class="modal-overlay">
    <div class="modal" role="dialog" aria-modal="true" :aria-labelledby="titleId" @click.stop>
      <header class="modal-header">
        <h3 :id="titleId">{{ title }}</h3>
      </header>

      <form class="modal-form" @submit.prevent="submit">
        <label>
          Email
          <input
            v-model.trim="form.email"
            type="email"
            autocomplete="email"
            maxlength="256"
            :class="{ 'modal-input--invalid': showEmailError }"
            :aria-invalid="showEmailError"
            required
          />
        </label>
        <label>
          First name
          <input
            v-model.trim="form.firstName"
            type="text"
            autocomplete="given-name"
            maxlength="128"
            :class="{ 'modal-input--invalid': showFirstNameError }"
            :aria-invalid="showFirstNameError"
            required
          />
        </label>
        <label>
          Last name
          <input
            v-model.trim="form.lastName"
            type="text"
            autocomplete="family-name"
            maxlength="128"
            :class="{ 'modal-input--invalid': showLastNameError }"
            :aria-invalid="showLastNameError"
            required
          />
        </label>
        <div class="modal-skills">
          <label>
            Skills
            <div class="modal-skills__input">
              <input
                v-model.trim="skillInput"
                type="text"
                maxlength="128"
                placeholder="Add a skill"
                @keydown.enter.prevent="addSkill"
              />
              <button type="button" class="modal-secondary" @click="addSkill">Add</button>
            </div>
          </label>
          <ul v-if="form.skills.length" class="modal-skills__list">
            <li v-for="skill in form.skills" :key="skill.name.toLowerCase()">
              <span class="modal-skill__name">
                {{ skill.name }}
                <span v-if="skill.source === 'CvExtraction'" class="modal-skill__badge">
                  {{ cvBadge(skill) }}
                </span>
              </span>
              <button type="button" @click="removeSkill(skill)">Remove</button>
            </li>
          </ul>
        </div>

        <p v-if="error" class="modal-error" role="alert">{{ error }}</p>

        <div class="modal-actions">
          <button type="button" class="modal-secondary" @click="emit('close')">Cancel</button>
          <button type="submit" :disabled="loading">
            {{ loading ? actionLabel.loading : actionLabel.idle }}
          </button>
        </div>
      </form>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, reactive, ref, watch } from "vue";
import type { UserFormValues, UserSkill } from "../../models/users";

const props = defineProps<{
  open: boolean;
  loading: boolean;
  error?: string | null;
  mode?: "create" | "update";
  initialValue?: UserFormValues | null;
}>();

const emit = defineEmits<{
  (event: "close"): void;
  (event: "submit", payload: UserFormValues): void;
}>();

const form = reactive<UserFormValues>({
  email: "",
  firstName: "",
  lastName: "",
  skills: []
});

const skillInput = ref("");
const submitAttempted = ref(false);

const resolvedMode = computed(() => props.mode ?? "create");
const title = computed(() => (resolvedMode.value === "update" ? "Update user" : "Create user"));
const titleId = computed(() =>
  resolvedMode.value === "update" ? "user-modal-title-update" : "user-modal-title-create"
);
const actionLabel = computed(() =>
  resolvedMode.value === "update"
    ? { idle: "Update", loading: "Updating..." }
    : { idle: "Create", loading: "Creating..." }
);

const showEmailError = computed(() => submitAttempted.value && !form.email);
const showFirstNameError = computed(() => submitAttempted.value && !form.firstName);
const showLastNameError = computed(() => submitAttempted.value && !form.lastName);
const hasMissingRequired = computed(() => !form.email || !form.firstName || !form.lastName);

// Same rule as the API: names are compared trimmed and case-insensitively.
const skillKey = (name: string) => name.trim().toUpperCase();

const reset = () => {
  form.email = props.initialValue?.email ?? "";
  form.firstName = props.initialValue?.firstName ?? "";
  form.lastName = props.initialValue?.lastName ?? "";
  form.skills = props.initialValue?.skills.map((skill) => ({ ...skill })) ?? [];
  skillInput.value = "";
  submitAttempted.value = false;
};

const addSkill = () => {
  const name = skillInput.value.trim();
  if (!name) {
    return;
  }

  if (!form.skills.some((skill) => skillKey(skill.name) === skillKey(name))) {
    form.skills.push({ name, source: "Manual", confidence: null });
  }

  skillInput.value = "";
};

const removeSkill = (skill: UserSkill) => {
  form.skills = form.skills.filter((item) => item !== skill);
};

const cvBadge = (skill: UserSkill) =>
  skill.confidence === null ? "from CV" : `from CV · ${Math.round(skill.confidence * 100)}%`;

const submit = () => {
  submitAttempted.value = true;
  if (hasMissingRequired.value) {
    return;
  }

  emit("submit", {
    email: form.email,
    firstName: form.firstName,
    lastName: form.lastName,
    skills: form.skills.map((skill) => ({ ...skill }))
  });
};

watch(
  () => [props.open, props.initialValue, props.mode] as const,
  ([isOpen]) => {
    if (isOpen) {
      reset();
    }
  }
);
</script>

<style scoped src="../../styles/user-modal.css"></style>
