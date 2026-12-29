-- Quote, price and discount guards (sales). Hand-written; reviewed by: Claude (triggers, and one backfill).

-- 0) Orders made before discounts existed: the price before the discount is the price.
UPDATE sales.sales_order_lines SET base_price = unit_price;

-- 1) How the price of an order line came about is fixed like the price itself, and so is the quote an order came from.
CREATE OR REPLACE FUNCTION sales.fn_order_line_price_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.base_price <> OLD.base_price OR NEW.discount_percent <> OLD.discount_percent OR NEW.agreed_price IS DISTINCT FROM OLD.agreed_price THEN
        RAISE EXCEPTION 'Sales order line % price cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_order_lines_price_fixed BEFORE UPDATE ON sales.sales_order_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_order_line_price_fixed();

CREATE OR REPLACE FUNCTION sales.fn_order_quote_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.quote_id IS DISTINCT FROM OLD.quote_id THEN
        RAISE EXCEPTION 'The quote sales order % was made from cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_orders_quote_fixed BEFORE UPDATE ON sales.sales_orders FOR EACH ROW EXECUTE FUNCTION sales.fn_order_quote_fixed();

-- 2) A quote is corrected while it waits; once decided only its last day (later) and the customer's answer change. A declined one is final.
CREATE OR REPLACE FUNCTION sales.fn_quote_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.customer_code IS DISTINCT FROM OLD.customer_code OR NEW.customer_name <> OLD.customer_name OR NEW.currency_code <> OLD.currency_code
        OR NEW.quote_date <> OLD.quote_date OR NEW.valid_until < OLD.valid_until OR NEW.net_total <> OLD.net_total OR NEW.tax_total <> OLD.tax_total)) THEN
        RAISE EXCEPTION 'Quote % number cannot change, nor what it offers once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.outcome = 'Declined' AND NEW.outcome <> OLD.outcome THEN
        RAISE EXCEPTION 'Quote % is declined and cannot reopen', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_quotes_fixed BEFORE UPDATE ON sales.sales_quotes FOR EACH ROW EXECUTE FUNCTION sales.fn_quote_fixed();
CREATE TRIGGER trg_sales_quotes_no_delete BEFORE DELETE ON sales.sales_quotes FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();

CREATE OR REPLACE FUNCTION sales.fn_quote_lines_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sales.sales_quotes WHERE id = OLD.quote_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on sales.sales_quote_lines is not allowed: the quote is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

CREATE TRIGGER trg_sales_quote_lines_no_delete BEFORE DELETE ON sales.sales_quote_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_quote_lines_no_delete();
CREATE TRIGGER trg_sales_quote_lines_frozen BEFORE UPDATE ON sales.sales_quote_lines FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();

-- 3) A price list is switched off, not deleted. Its prices may go: orders and quotes keep the price they were made with.
CREATE TRIGGER trg_price_lists_no_delete BEFORE DELETE ON sales.price_lists FOR EACH ROW EXECUTE FUNCTION sales.fn_block_change();
