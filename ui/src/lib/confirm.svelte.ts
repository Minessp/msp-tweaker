export type DialogSpec = {
  risk?: 'red' | 'black';
  title: string;
  body: string;
  change?: string;
  ok: string;
  danger?: boolean;
};

export const dialog = $state({ spec: null as DialogSpec | null, resolve: null as ((ok: boolean) => void) | null });

/// One dialog at a time; resolves true only on the confirm button.
export function confirm(spec: DialogSpec): Promise<boolean> {
  dialog.resolve?.(false);
  return new Promise((resolve) => {
    dialog.spec = spec;
    dialog.resolve = resolve;
  });
}

export function answer(ok: boolean) {
  const r = dialog.resolve;
  dialog.spec = null;
  dialog.resolve = null;
  r?.(ok);
}
