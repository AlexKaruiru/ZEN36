-- Fee billing items guard (edu). Hand-written; reviewed by: Claude (trigger only, no data change).
-- Items are what an invoice charged: written with the billing, never changed.

CREATE TRIGGER trg_fee_billing_items_frozen BEFORE UPDATE OR DELETE ON edu.fee_billing_items FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
