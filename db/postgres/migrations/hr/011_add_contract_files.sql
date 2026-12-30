-- AddContractFiles (hr). Generated from the EF model on 2026-12-30; reviewed by: Claude (a new table only)

CREATE TABLE hr.contract_files (
    id uuid NOT NULL,
    contract_id uuid,
    name character varying(200),
    file_name character varying(200) NOT NULL,
    content_type character varying(100) NOT NULL,
    size_bytes bigint NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_contract_files PRIMARY KEY (id),
    CONSTRAINT ck_contract_files_template_named CHECK ((contract_id IS NULL) = (name IS NOT NULL) AND size_bytes > 0),
    CONSTRAINT fk_contract_files_staff_contract_contract_id FOREIGN KEY (contract_id) REFERENCES hr.staff_contracts (id) ON DELETE RESTRICT
);

CREATE INDEX ix_contract_files_contract_id ON hr.contract_files (contract_id);
