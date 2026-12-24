-- AddCompanyDetails (iam). Generated from the EF model on 2026-12-24; reviewed by: Claude (new table only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE iam.company_details (
    id uuid NOT NULL,
    address character varying(300),
    phone character varying(50),
    email character varying(100),
    website character varying(100),
    tax_pin character varying(20),
    logo character varying(200000),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_company_details PRIMARY KEY (id),
    CONSTRAINT fk_company_details_org_units_id FOREIGN KEY (id) REFERENCES iam.org_units (id) ON DELETE RESTRICT
);
