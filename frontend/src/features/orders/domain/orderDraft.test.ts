import { describe, expect, it } from "vitest";
import { DRAFT_MAX_AGE_MS, draftAge, isWorthKeeping, readDraft, toDraft } from "./orderDraft";
import { emptyOrderForm, type Line } from "./orderFormModel";

const line = { key: "k1", product: { id: "p1", name: "كريم", imageUrl: null, templateCode: "beauty" }, variants: [], variantId: "v1", quantity: 2 } as unknown as Line;

describe("new-order draft (D-191)", () => {
  it("keeps a form only once something was entered", () => {
    expect(isWorthKeeping(emptyOrderForm(null))).toBe(false);
    expect(isWorthKeeping({ ...emptyOrderForm(null), note: "  " })).toBe(false);
    expect(isWorthKeeping(emptyOrderForm("c1"))).toBe(true);
    expect(isWorthKeeping(emptyOrderForm(null, [line]))).toBe(true);
  });

  it("stores lines by product, variant and quantity, and reads them back", () => {
    const draft = toDraft({ ...emptyOrderForm("c1", [line]), note: "بعد العصر" }, 1000);
    expect(draft.lines).toEqual([{ productId: "p1", variantId: "v1", quantity: 2 }]);
    expect(draft.fields).not.toHaveProperty("lines");
    const back = readDraft(JSON.stringify(draft), 2000);
    expect(back?.fields.note).toBe("بعد العصر");
    expect(back?.fields.customerId).toBe("c1");
    expect(back?.lines).toHaveLength(1);
  });

  it("drops broken, old or foreign drafts and bad lines", () => {
    const now = Date.now();
    expect(readDraft(null, now)).toBeNull();
    expect(readDraft("{not json", now)).toBeNull();
    expect(readDraft(JSON.stringify({ v: 99, savedAt: now, fields: {}, lines: [] }), now)).toBeNull();
    expect(readDraft(JSON.stringify(toDraft(emptyOrderForm("c1"), now - DRAFT_MAX_AGE_MS - 1)), now)).toBeNull();
    const bad = { ...toDraft(emptyOrderForm("c1"), now), lines: [{ productId: "p1", variantId: "v1", quantity: 0 }, { productId: 5 }] };
    expect(readDraft(JSON.stringify(bad), now)?.lines).toEqual([]);
  });

  it("says how old the draft is the Levantine way", () => {
    const now = 10 * 24 * 3600_000;
    expect(draftAge(now - 20_000, now)).toBe("هلّق");
    expect(draftAge(now - 2 * 60_000, now)).toBe("من دقيقتين");
    expect(draftAge(now - 5 * 60_000, now)).toBe("من 5 دقايق");
    expect(draftAge(now - 3 * 3600_000, now)).toBe("من 3 ساعات");
    expect(draftAge(now - 24 * 3600_000, now)).toBe("مبارح");
  });
});
