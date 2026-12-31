-- AddOffersOnOrders (sales). Generated from the EF model on 2026-12-31; reviewed by: Claude (new empty columns, no data change)

ALTER TABLE sales.sales_quote_lines ADD offer_code character varying(20);

ALTER TABLE sales.sales_quote_lines ADD offer_name character varying(60);

ALTER TABLE sales.sales_order_lines ADD offer_code character varying(20);

ALTER TABLE sales.sales_order_lines ADD offer_name character varying(60);
