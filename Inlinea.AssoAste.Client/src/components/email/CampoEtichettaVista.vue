<script setup lang="ts">
import { computed } from 'vue'
import { NodeViewWrapper, nodeViewProps } from '@tiptap/vue-3'

const props = defineProps(nodeViewProps)
const chiave = computed(() => props.node.attrs.chiave as string)
const etichetta = computed(() => (props.extension.options.etichette as Record<string, string>)[chiave.value])
const modificabile = computed(() => props.editor.isEditable)
</script>

<template>
  <NodeViewWrapper as="span" class="campo" data-drag-handle>
    <el-tag
      size="small" disable-transitions :closable="modificabile"
      :type="etichetta ? 'primary' : 'danger'" :effect="selected ? 'dark' : 'light'"
      :title="etichetta ? 'Trascina per spostare, × per eliminare' : 'Campo non valido per questo modello: eliminalo'"
      @close="deleteNode()"
    >{{ etichetta ?? chiave }}</el-tag>
  </NodeViewWrapper>
</template>

<style scoped>
.campo { display: inline-block; margin: 0 1px; vertical-align: baseline; user-select: none; cursor: grab; }
</style>
