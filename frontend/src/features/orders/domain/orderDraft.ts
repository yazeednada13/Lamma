// New-order draft (D-191): kept only in this browser, per user, so a weak connection or a closed tab does not lose
// an order being written. Pure rules here (unit-tested); storage and UI live in components/useOrderDraft.
import type { OrderFormState } from "./orderFormModel";

export const DRAFT_VERSION = 1;
export const DRAFT_MAX_AGE_MS = 7 * 24 * 60 * 60 * 1000;

export const draftKey = (userId: string) => `lamma.orderDraft.${userId}`;

/** What the draft keeps of a line: the product is fetched again on restore, so prices and stock are current. */
export interface DraftLine {
  productId: string;
  variantId: string;
  quantity: number;
}

export interface OrderDraft {
  v: typeof DRAFT_VERSION;
  savedAt: number;
  fields: Omit<OrderFormState, "lines">;
  lines: DraftLine[];
}

/** A form is worth keeping once the merchant has typed or picked something. */
export function isWorthKeeping(form: OrderFormState): boolean {
  return (
    Boolean(form.customerId) ||
    form.lines.length > 0 ||
    form.note.trim() !== "" ||
    form.address.trim() !== "" ||
    form.recipientName.trim() !== "" ||
    form.depositAmount.trim() !== ""
  );
}

export function toDraft(form: OrderFormState, now: number): OrderDraft {
  const { lines, ...fields } = form;
  return {
    v: DRAFT_VERSION,
    savedAt: now,
    fields,
    lines: lines.map((l) => ({ productId: l.product.id, variantId: l.variantId, quantity: l.quantity })),
  };
}

/** Reads a stored draft; null when missing, broken, from another version or older than a week. */
export function readDraft(raw: string | null, now: number): OrderDraft | null {
  if (!raw) return null;
  try {
    const d = JSON.parse(raw) as Partial<OrderDraft>;
    if (d.v !== DRAFT_VERSION || typeof d.savedAt !== "number" || !d.fields || !Array.isArray(d.lines)) return null;
    if (now - d.savedAt > DRAFT_MAX_AGE_MS || d.savedAt > now + 60_000) return null;
    const lines = d.lines.filter(
      (l): l is DraftLine =>
        typeof l?.productId === "string" && typeof l.variantId === "string" && Number.isInteger(l.quantity) && l.quantity > 0,
    );
    return { v: DRAFT_VERSION, savedAt: d.savedAt, fields: d.fields, lines };
  } catch {
    return null;
  }
}

/** «قبل 5 دقايق», «من ساعتين», «مبارح»: how old the draft is, for the restore bar. */
export function draftAge(savedAt: number, now: number): string {
  const minutes = Math.max(0, Math.round((now - savedAt) / 60_000));
  if (minutes < 1) return "هلّق";
  if (minutes < 60) return minutes === 1 ? "من دقيقة" : minutes === 2 ? "من دقيقتين" : `من ${minutes} ${minutes <= 10 ? "دقايق" : "دقيقة"}`;
  const hours = Math.round(minutes / 60);
  if (hours < 24) return hours === 1 ? "من ساعة" : hours === 2 ? "من ساعتين" : `من ${hours} ${hours <= 10 ? "ساعات" : "ساعة"}`;
  const days = Math.round(hours / 24);
  return days === 1 ? "مبارح" : days === 2 ? "من يومين" : `من ${days} أيام`;
}
