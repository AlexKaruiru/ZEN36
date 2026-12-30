-- Landed cost guards (inv). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The costs a line adds are fixed like its quantity and unit cost (002).
CREATE OR REPLACE FUNCTION inv.fn_line_added_cost_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.added_cost IS DISTINCT FROM OLD.added_cost THEN
        RAISE EXCEPTION 'The added cost of stock document line % cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_stock_document_lines_added_cost BEFORE UPDATE ON inv.stock_document_lines FOR EACH ROW EXECUTE FUNCTION inv.fn_line_added_cost_fixed();
