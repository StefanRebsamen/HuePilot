<template>
  <header
    v-if="$nav.currentLayout !== 'cover'"
    class="absolute top-0 left-0 right-0
           flex items-center justify-between
           px-12 py-2
           text-sm text-gray-500"
  >
    <span>HuePilot</span>

    <img src="./images/logo.svg" class="h-6" />
  </header>
</template>