-- The offer in the price of an order line is fixed like the price itself (sales). Hand-written; reviewed by: Claude (one function replaced).
-- Quote lines cannot be updated at all (008).
CREATE OR REPLACE FUNCTION sales.fn_order_line_price_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.base_price <> OLD.base_price OR NEW.discount_percent <> OLD.discount_percent OR NEW.agreed_price IS DISTINCT FROM OLD.agreed_price
       OR NEW.offer_code IS DISTINCT FROM OLD.offer_code OR NEW.offer_name IS DISTINCT FROM OLD.offer_name THEN
        RAISE EXCEPTION 'Sales order line % price cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;
