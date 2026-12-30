-- Batch guards (proc). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Like the receipt lines they belong to: never changed, never deleted.
CREATE TRIGGER trg_goods_receipt_batches_frozen BEFORE UPDATE OR DELETE ON proc.goods_receipt_batches FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
