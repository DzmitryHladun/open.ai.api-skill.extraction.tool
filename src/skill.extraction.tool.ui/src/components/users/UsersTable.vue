<template>
  <section class="users-table">
    <div class="users-table__controls">
      <div class="users-table__filters">
        <label class="users-table__search">
          <span>Search</span>
          <input
            v-model="searchText"
            type="search"
            maxlength="256"
            placeholder="Email, first name or last name"
          />
        </label>
        <label class="users-table__search">
          <span>Skill</span>
          <input v-model="skillText" type="search" maxlength="128" placeholder="Exact skill, e.g. C#" />
        </label>
      </div>
      <div class="users-table__meta">
        <span>Page {{ pageNumber }}</span>
        <span>Oldest first</span>
      </div>
    </div>

    <div class="users-table__scroll">
      <table aria-label="Users" :aria-busy="loading">
        <thead>
          <tr>
            <th scope="col">Email</th>
            <th scope="col">First Name</th>
            <th scope="col">Last Name</th>
            <th scope="col">Skills</th>
            <th scope="col">Created At</th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="user in users"
            :key="user.id"
            :class="{ selected: user.id === selectedUserId }"
            :aria-selected="user.id === selectedUserId"
            @click="emit('select', user)"
          >
            <td>{{ user.email }}</td>
            <td>{{ user.firstName }}</td>
            <td>{{ user.lastName }}</td>
            <td>
              <span v-if="!user.skills.length">-</span>
              <ul v-else class="users-table__skills">
                <li
                  v-for="skill in user.skills"
                  :key="skill.name"
                  class="skill-chip"
                  :class="{ 'skill-chip--cv': skill.source === 'CvExtraction' }"
                  :title="skillTitle(skill)"
                >
                  {{ skill.name }}
                </li>
              </ul>
            </td>
            <td>{{ formatDate(user.createdAtUtc) }}</td>
          </tr>
          <tr v-if="users.length === 0 && !loading">
            <td colspan="5" class="users-table__empty">
              {{ hasFilters ? "No users match these filters." : "No users found." }}
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div class="users-table__pagination">
      <button type="button" :disabled="!hasPrevious || loading" @click="emit('previous')">Previous</button>
      <button type="button" :disabled="!hasNext || loading" @click="emit('next')">Next</button>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from "vue";
import type { UserDto, UserFilters, UserSkill } from "../../models/users";

const FILTER_DEBOUNCE_MS = 300;

const props = defineProps<{
  users: UserDto[];
  selectedUserId?: string | null;
  loading: boolean;
  pageNumber: number;
  hasPrevious: boolean;
  hasNext: boolean;
}>();

const emit = defineEmits<{
  (event: "select", user: UserDto): void;
  (event: "previous"): void;
  (event: "next"): void;
  (event: "filter", filters: UserFilters): void;
}>();

const searchText = ref("");
const skillText = ref("");
const hasFilters = computed(() => Boolean(searchText.value.trim() || skillText.value.trim()));

let debounceTimer: ReturnType<typeof setTimeout> | undefined;

// Filtering happens on the server, so wait for typing to pause before asking for a new page.
watch([searchText, skillText], ([search, skill]) => {
  clearTimeout(debounceTimer);
  debounceTimer = setTimeout(() => emit("filter", { search: search.trim(), skill: skill.trim() }), FILTER_DEBOUNCE_MS);
});

onBeforeUnmount(() => clearTimeout(debounceTimer));

const skillTitle = (skill: UserSkill) => {
  if (skill.source !== "CvExtraction") {
    return "Added manually";
  }

  return skill.confidence === null
    ? "Extracted from CV"
    : `Extracted from CV (${Math.round(skill.confidence * 100)}% confidence)`;
};

const formatDate = (value: string) => {
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? "-" : parsed.toLocaleString();
};
</script>

<style scoped src="../../styles/users-table.css"></style>
