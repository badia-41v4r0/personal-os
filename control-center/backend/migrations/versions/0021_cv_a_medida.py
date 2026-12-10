"""CV y carta a medida: CV maestro (una fila), adaptaciones por candidatura y documentos ligados a una candidatura.

Revision ID: 0021
Revises: 0020
"""
import sqlalchemy as sa
from alembic import op

revision = "0021"
down_revision = "0020"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.create_table(
        "career_master_cv",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("data", sa.JSON(), nullable=False),
        sa.Column("source_sha", sa.String(64), nullable=False, server_default=""),
        sa.Column("updated_at", sa.DateTime(), nullable=False),
    )
    op.create_table(
        "tailored_docs",
        sa.Column("id", sa.String(36), primary_key=True),
        sa.Column("application_id", sa.Integer(), sa.ForeignKey("job_applications.id", ondelete="CASCADE"), nullable=False, index=True),
        sa.Column("status", sa.String(16), nullable=False, index=True, server_default="generando"),
        sa.Column("language", sa.String(8), nullable=False, server_default="es"),
        sa.Column("offer", sa.JSON(), nullable=False),
        sa.Column("cv", sa.JSON(), nullable=False),
        sa.Column("letter", sa.Text(), nullable=False, server_default=""),
        sa.Column("warnings", sa.JSON(), nullable=False),
        sa.Column("then_apply_url", sa.String(2000), nullable=False, server_default=""),
        sa.Column("cv_doc_id", sa.Integer(), nullable=True),
        sa.Column("letter_doc_id", sa.Integer(), nullable=True),
        sa.Column("session_id", sa.String(36), nullable=True),
        sa.Column("error", sa.String(1000), nullable=False, server_default=""),
        sa.Column("created_at", sa.DateTime(), nullable=False),
        sa.Column("updated_at", sa.DateTime(), nullable=False),
    )
    with op.batch_alter_table("career_documents") as b:
        b.add_column(sa.Column("application_id", sa.Integer(), nullable=True))


def downgrade() -> None:
    with op.batch_alter_table("career_documents") as b:
        b.drop_column("application_id")
    op.drop_table("tailored_docs")
    op.drop_table("career_master_cv")
