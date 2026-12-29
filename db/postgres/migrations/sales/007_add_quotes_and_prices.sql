-- AddQuotesAndPrices (sales). Generated from the EF model on 2026-12-29; reviewed by: Claude (new tables and columns; base_price of existing lines is filled in 008)

ALTER TABLE sales.sales_orders ADD quote_id uuid;

ALTER TABLE sales.sales_orders ADD quote_number character varying(20);

ALTER TABLE sales.sales_order_lines ADD agreed_price numeric(19,6);

ALTER TABLE sales.sales_order_lines ADD base_price numeric(19,6) NOT NULL DEFAULT 0.0;

ALTER TABLE sales.sales_order_lines ADD discount_percent numeric(5,2) NOT NULL DEFAULT 0.0;

CREATE TABLE sales.price_lists (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    currency_code character varying(3) NOT NULL,
    is_default boolean NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_price_lists PRIMARY KEY (id),
    CONSTRAINT ck_price_lists_default CHECK (is_active OR NOT is_default)
);

CREATE TABLE sales.sales_quotes (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    customer_code character varying(20),
    customer_name character varying(200) NOT NULL,
    currency_code character varying(3) NOT NULL,
    quote_date date NOT NULL,
    valid_until date NOT NULL,
    reference character varying(50),
    notes character varying(500),
    outcome character varying(20) NOT NULL,
    decline_reason character varying(200),
    order_id uuid,
    order_number character varying(20),
    net_total numeric(19,4) NOT NULL,
    tax_total numeric(19,4) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    maker character varying(100),
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_sales_quotes PRIMARY KEY (id),
    CONSTRAINT ck_sales_quotes_dates CHECK (valid_until >= quote_date),
    CONSTRAINT ck_sales_quotes_outcome CHECK ((outcome = 'Ordered') = (order_id IS NOT NULL) AND (outcome = 'Declined') = (decline_reason IS NOT NULL))
);

CREATE TABLE sales.customer_terms (
    id uuid NOT NULL,
    customer_code character varying(20) NOT NULL,
    price_list_id uuid,
    discount_percent numeric(5,2) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_customer_terms PRIMARY KEY (id),
    CONSTRAINT ck_customer_terms_discount CHECK (discount_percent BETWEEN 0 AND 100),
    CONSTRAINT fk_customer_terms_price_lists_price_list_id FOREIGN KEY (price_list_id) REFERENCES sales.price_lists (id) ON DELETE RESTRICT
);

CREATE TABLE sales.list_prices (
    id uuid NOT NULL,
    price_list_id uuid NOT NULL,
    item_code character varying(30) NOT NULL,
    min_quantity numeric(19,4) NOT NULL,
    effective_from date NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_list_prices PRIMARY KEY (id),
    CONSTRAINT ck_list_prices_values CHECK (min_quantity >= 0 AND unit_price >= 0),
    CONSTRAINT fk_list_prices_price_lists_price_list_id FOREIGN KEY (price_list_id) REFERENCES sales.price_lists (id) ON DELETE CASCADE
);

CREATE TABLE sales.sales_quote_lines (
    id uuid NOT NULL,
    quote_id uuid NOT NULL,
    line_no integer NOT NULL,
    item_code character varying(30),
    income_account_code character varying(20) NOT NULL,
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    base_price numeric(19,6) NOT NULL,
    discount_percent numeric(5,2) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    agreed_price numeric(19,6),
    tax_code character varying(20),
    net numeric(19,4) NOT NULL,
    tax numeric(19,4) NOT NULL,
    CONSTRAINT pk_sales_quote_lines PRIMARY KEY (id),
    CONSTRAINT ck_sales_quote_lines_amounts CHECK (quantity > 0 AND base_price >= 0 AND discount_percent BETWEEN 0 AND 100 AND unit_price >= 0),
    CONSTRAINT fk_sales_quote_lines_sales_quotes_quote_id FOREIGN KEY (quote_id) REFERENCES sales.sales_quotes (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX ix_customer_terms_customer_code ON sales.customer_terms (customer_code);

CREATE INDEX ix_customer_terms_price_list_id ON sales.customer_terms (price_list_id);

CREATE UNIQUE INDEX ix_list_prices_price_list_id_item_code_min_quantity_effective_ ON sales.list_prices (price_list_id, item_code, min_quantity, effective_from);

CREATE UNIQUE INDEX ix_price_lists_code ON sales.price_lists (code);

CREATE UNIQUE INDEX ux_price_lists_default ON sales.price_lists (currency_code) WHERE is_default;

CREATE UNIQUE INDEX ix_sales_quote_lines_quote_id_line_no ON sales.sales_quote_lines (quote_id, line_no);

CREATE UNIQUE INDEX ix_sales_quotes_number ON sales.sales_quotes (number);

CREATE UNIQUE INDEX ix_sales_quotes_order_id ON sales.sales_quotes (order_id);

CREATE INDEX ix_sales_quotes_outcome_valid_until ON sales.sales_quotes (outcome, valid_until);
