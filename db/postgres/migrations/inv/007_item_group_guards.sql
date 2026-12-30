-- Item group guards (inv). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Items name their group by its code: it never changes, and a group is switched off, not deleted.
CREATE TRIGGER trg_item_groups_code_fixed BEFORE UPDATE ON inv.item_groups FOR EACH ROW EXECUTE FUNCTION inv.fn_code_fixed();
CREATE TRIGGER trg_item_groups_no_delete BEFORE DELETE ON inv.item_groups FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
