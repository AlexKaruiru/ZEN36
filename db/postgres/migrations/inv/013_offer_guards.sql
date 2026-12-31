-- Offer guards (inv). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Receipts name an offer by its code: it never changes, and an offer is stopped, not deleted. A stopped one stays as it was.
CREATE OR REPLACE FUNCTION inv.fn_offer_stopped_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.stopped_at IS NOT NULL THEN
        RAISE EXCEPTION 'Offer % was stopped and cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_offers_code_fixed BEFORE UPDATE ON inv.offers FOR EACH ROW EXECUTE FUNCTION inv.fn_code_fixed();
CREATE TRIGGER trg_offers_stopped_fixed BEFORE UPDATE ON inv.offers FOR EACH ROW EXECUTE FUNCTION inv.fn_offer_stopped_fixed();
CREATE TRIGGER trg_offers_no_delete BEFORE DELETE ON inv.offers FOR EACH ROW EXECUTE FUNCTION inv.fn_block_change();
