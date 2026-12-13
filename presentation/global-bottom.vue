<template>
  <footer
    v-if="$nav.currentLayout !== 'cover'"
    class="absolute bottom-0 left-0 right-0
           grid grid-cols-3
           px-12 py-2
           text-xs text-gray-500"
  >
    <span>Stefan Rebsamen</span>

    <span class="text-center">
      Noser Engineering
    </span>

    <span class="text-right">
      {{ $nav.currentPage }} / {{ $nav.total }}
    </span>
  </footer>
</template>