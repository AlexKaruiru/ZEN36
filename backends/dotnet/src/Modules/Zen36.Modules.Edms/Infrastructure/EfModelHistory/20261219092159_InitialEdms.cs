using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Edms.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219092159_InitialEdms : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "edms");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "edms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                changed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                old_values = table.Column<string>(type: "jsonb", nullable: true),
                new_values = table.Column<string>(type: "jsonb", nullable: true),
                trace_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_log", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "document_counters",
            schema: "edms",
            columns: table => new
            {
                series = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                last_number = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_document_counters", x => x.series);
            });

        migrationBuilder.CreateTable(
            name: "folders",
            schema: "edms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                path = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_folders", x => x.id);
                table.ForeignKey(
                    name: "fk_folders_folders_parent_id",
                    column: x => x.parent_id,
                    principalSchema: "edms",
                    principalTable: "folders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "documents",
            schema: "edms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                folder_id = table.Column<Guid>(type: "uuid", nullable: true),
                category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                tags = table.Column<List<string>>(type: "text[]", nullable: false),
                retain_until = table.Column<DateOnly>(type: "date", nullable: true),
                legal_hold = table.Column<bool>(type: "boolean", nullable: false),
                archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                current_version = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_documents", x => x.id);
                table.CheckConstraint("ck_documents_version", "current_version >= 1");
                table.ForeignKey(
                    name: "fk_documents_folders_folder_id",
                    column: x => x.folder_id,
                    principalSchema: "edms",
                    principalTable: "folders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "document_links",
            schema: "edms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                document_id = table.Column<Guid>(type: "uuid", nullable: false),
                module = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                record_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                record_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_document_links", x => x.id);
                table.ForeignKey(
                    name: "fk_document_links_documents_document_id",
                    column: x => x.document_id,
                    principalSchema: "edms",
                    principalTable: "documents",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "document_versions",
            schema: "edms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                document_id = table.Column<Guid>(type: "uuid", nullable: false),
                version_no = table.Column<int>(type: "integer", nullable: false),
                file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_document_versions", x => x.id);
                table.CheckConstraint("ck_document_versions_file", "size_bytes > 0 AND length(sha256) = 64");
                table.ForeignKey(
                    name: "fk_document_versions_documents_document_id",
                    column: x => x.document_id,
                    principalSchema: "edms",
                    principalTable: "documents",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "edms",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "edms",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_document_links_document_id_module_record_type_record_id",
            schema: "edms",
            table: "document_links",
            columns: new[] { "document_id", "module", "record_type", "record_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_document_links_module_record_type_record_id",
            schema: "edms",
            table: "document_links",
            columns: new[] { "module", "record_type", "record_id" });

        migrationBuilder.CreateIndex(
            name: "ix_document_versions_document_id_version_no",
            schema: "edms",
            table: "document_versions",
            columns: new[] { "document_id", "version_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_document_versions_sha256",
            schema: "edms",
            table: "document_versions",
            column: "sha256");

        migrationBuilder.CreateIndex(
            name: "ix_documents_folder_id",
            schema: "edms",
            table: "documents",
            column: "folder_id");

        migrationBuilder.CreateIndex(
            name: "ix_documents_number",
            schema: "edms",
            table: "documents",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_documents_tags",
            schema: "edms",
            table: "documents",
            column: "tags")
            .Annotation("Npgsql:IndexMethod", "gin");

        migrationBuilder.CreateIndex(
            name: "ix_folders_parent_id",
            schema: "edms",
            table: "folders",
            column: "parent_id");

        migrationBuilder.CreateIndex(
            name: "ix_folders_path",
            schema: "edms",
            table: "folders",
            column: "path",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "edms");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "edms");

        migrationBuilder.DropTable(
            name: "document_links",
            schema: "edms");

        migrationBuilder.DropTable(
            name: "document_versions",
            schema: "edms");

        migrationBuilder.DropTable(
            name: "documents",
            schema: "edms");

        migrationBuilder.DropTable(
            name: "folders",
            schema: "edms");
    }
}
