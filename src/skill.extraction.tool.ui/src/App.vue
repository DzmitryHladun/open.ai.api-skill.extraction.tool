<template>
  <div class="app-shell">
    <header class="app-header">
      <div class="app-header__titles">
        <h1>Skill Extraction Tool</h1>
        <p class="app-subtitle">UI starter</p>
      </div>
      <div v-if="account" class="app-account">
        <span>{{ account.name || account.username }}</span>
        <button type="button" @click="signOut">Sign out</button>
      </div>
    </header>
    <main class="app-content">
      <RouterView />
    </main>
  </div>
</template>

<script setup lang="ts">
import { RouterView } from "vue-router";
import { account, signOut } from "./auth/auth";
</script>

<style scoped src="./styles/app.css"></style>
