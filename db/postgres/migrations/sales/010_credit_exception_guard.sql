-- Credit guard (sales). Hand-written; reviewed by: Claude (one trigger).

-- Why an order was approved over the customer's credit is written with the approval and stays.
CREATE OR REPLACE FUNCTION sales.fn_order_credit_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status = 'Approved' AND NEW.credit_exception IS DISTINCT FROM OLD.credit_exception THEN
        RAISE EXCEPTION 'The credit exception of sales order % cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_orders_credit_fixed BEFORE UPDATE ON sales.sales_orders FOR EACH ROW EXECUTE FUNCTION sales.fn_order_credit_fixed();
