import { useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { fetchProductWithVariants } from "../api/ordersApi";
import { draftAge, draftKey, isWorthKeeping, readDraft, toDraft, type OrderDraft } from "../domain/orderDraft";
import { emptyOrderForm, newLineKey, type Line, type OrderFormState } from "../domain/orderFormModel";

const SAVE_AFTER_MS = 600;

// Browser storage can be missing or blocked (private mode, full quota): a draft is a convenience, never an error.
const storage = {
  get: (key: string) => {
    try {
      return window.localStorage.getItem(key);
    } catch {
      return null;
    }
  },
  set: (key: string, value: string) => {
    try {
      window.localStorage.setItem(key, value);
    } catch {
      /* not saved; the order form still works */
    }
  },
  remove: (key: string) => {
    try {
      window.localStorage.removeItem(key);
    } catch {
      /* nothing to clear */
    }
  },
};

/**
 * The new-order draft (D-191). While the merchant writes, the form is kept in this browser (per user) a moment after
 * each change. Opening an empty new-order form offers the saved draft; nothing is saved until that offer is answered,
 * so an empty form never overwrites it. Restoring fetches the products again, so prices and stock are current.
 */
export function useOrderDraft({
  enabled,
  userId,
  form,
  setForm,
}: {
  enabled: boolean;
  userId: string;
  form: OrderFormState;
  setForm: (form: OrderFormState) => void;
}) {
  const queryClient = useQueryClient();
  const key = draftKey(userId);
  // Read once on mount; the age label is fixed then ("من 5 دقايق").
  const [offer, setOffer] = useState<(OrderDraft & { age: string }) | null>(() => {
    if (!enabled || isWorthKeeping(form)) return null;
    const now = Date.now();
    const saved = readDraft(storage.get(key), now);
    return saved ? { ...saved, age: draftAge(saved.savedAt, now) } : null;
  });
  const [restoring, setRestoring] = useState(false);

  useEffect(() => {
    if (!enabled || offer) return;
    const timer = window.setTimeout(() => {
      if (isWorthKeeping(form)) storage.set(key, JSON.stringify(toDraft(form, Date.now())));
      else storage.remove(key);
    }, SAVE_AFTER_MS);
    return () => window.clearTimeout(timer);
  }, [enabled, offer, form, key]);

  /** Rebuilds the form; lines whose product or variant is gone are skipped. Returns how many were skipped. */
  const restore = async (): Promise<number> => {
    if (!offer) return 0;
    setRestoring(true);
    const lines: Line[] = [];
    let skipped = 0;
    for (const saved of offer.lines) {
      try {
        const product = await fetchProductWithVariants(queryClient, saved.productId);
        const active = product.variants.filter((v) => !v.isArchived);
        if (product.isArchived || !active.some((v) => v.id === saved.variantId) || lines.some((l) => l.variantId === saved.variantId)) {
          skipped++;
          continue;
        }

        lines.push({ key: newLineKey(), product, variants: active, variantId: saved.variantId, quantity: saved.quantity });
      } catch {
        skipped++;
      }
    }

    setForm({ ...emptyOrderForm(null), ...offer.fields, lines });
    setOffer(null);
    setRestoring(false);
    return skipped;
  };

  const dismiss = () => {
    storage.remove(key);
    setOffer(null);
  };

  /** After the order is saved. */
  const clear = () => storage.remove(key);

  return { offer, restoring, restore, dismiss, clear };
}
