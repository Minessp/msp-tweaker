<script lang="ts">
  import PageHead from '../lib/PageHead.svelte';
  let { title }: { title: string } = $props();
</script>

<PageHead {title} />
