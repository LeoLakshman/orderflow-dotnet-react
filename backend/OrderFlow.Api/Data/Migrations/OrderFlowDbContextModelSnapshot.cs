using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderFlow.Api.Data;

#nullable disable

namespace OrderFlow.Api.Data.Migrations;

[DbContext(typeof(OrderFlowDbContext))]
partial class OrderFlowDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "8.0.11")
            .HasAnnotation("Relational:MaxIdentifierLength", 128);

        SqlServerModelBuilderExtensions.UseIdentityColumns(modelBuilder);

        modelBuilder.Entity("OrderFlow.Api.Models.Customer", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("datetimeoffset");
            b.Property<string>("Email").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<string>("Name").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<string>("Region").IsRequired().HasMaxLength(64).HasColumnType("nvarchar(64)");
            b.Property<string>("Segment").IsRequired().HasMaxLength(64).HasColumnType("nvarchar(64)");
            b.HasKey("Id");
            b.HasIndex("Email").IsUnique();
            b.ToTable("Customers");
        });

        modelBuilder.Entity("OrderFlow.Api.Models.Product", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<string>("Category").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            b.Property<string>("Name").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<string>("Sku").IsRequired().HasMaxLength(64).HasColumnType("nvarchar(64)");
            b.Property<int>("StockQuantity").HasColumnType("int");
            b.Property<decimal>("UnitPrice").HasPrecision(14, 2).HasColumnType("decimal(14,2)");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("datetimeoffset");
            b.HasKey("Id");
            b.HasIndex("Sku").IsUnique();
            b.ToTable("Products");
        });

        modelBuilder.Entity("OrderFlow.Api.Models.Order", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("datetimeoffset");
            b.Property<int>("CustomerId").HasColumnType("int");
            b.Property<DateTimeOffset?>("FulfilledAt").HasColumnType("datetimeoffset");
            b.Property<string>("Notes").IsRequired().HasMaxLength(500).HasColumnType("nvarchar(500)");
            b.Property<string>("OrderNumber").IsRequired().HasMaxLength(64).HasColumnType("nvarchar(64)");
            b.Property<string>("Status").IsRequired().HasMaxLength(32).HasColumnType("nvarchar(32)");
            b.Property<decimal>("TotalAmount").HasPrecision(14, 2).HasColumnType("decimal(14,2)");
            b.HasKey("Id");
            b.HasIndex("CustomerId");
            b.HasIndex("OrderNumber").IsUnique();
            b.HasIndex("Status");
            b.ToTable("Orders");
        });

        modelBuilder.Entity("OrderFlow.Api.Models.OrderItem", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<decimal>("LineTotal").HasPrecision(14, 2).HasColumnType("decimal(14,2)");
            b.Property<int>("OrderId").HasColumnType("int");
            b.Property<int>("ProductId").HasColumnType("int");
            b.Property<int>("Quantity").HasColumnType("int");
            b.Property<decimal>("UnitPrice").HasPrecision(14, 2).HasColumnType("decimal(14,2)");
            b.HasKey("Id");
            b.HasIndex("OrderId");
            b.HasIndex("ProductId");
            b.ToTable("OrderItems");
        });

        modelBuilder.Entity("OrderFlow.Api.Models.Invoice", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<decimal>("AmountDue").HasPrecision(14, 2).HasColumnType("decimal(14,2)");
            b.Property<DateTimeOffset>("DueAt").HasColumnType("datetimeoffset");
            b.Property<string>("InvoiceNumber").IsRequired().HasMaxLength(64).HasColumnType("nvarchar(64)");
            b.Property<DateTimeOffset>("IssuedAt").HasColumnType("datetimeoffset");
            b.Property<int>("OrderId").HasColumnType("int");
            b.Property<DateTimeOffset?>("PaidAt").HasColumnType("datetimeoffset");
            b.Property<string>("Status").IsRequired().HasMaxLength(32).HasColumnType("nvarchar(32)");
            b.HasKey("Id");
            b.HasIndex("InvoiceNumber").IsUnique();
            b.HasIndex("OrderId").IsUnique();
            b.ToTable("Invoices");
        });

        modelBuilder.Entity("OrderFlow.Api.Models.Order", b =>
        {
            b.HasOne("OrderFlow.Api.Models.Customer", "Customer").WithMany("Orders").HasForeignKey("CustomerId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.Navigation("Customer");
        });

        modelBuilder.Entity("OrderFlow.Api.Models.OrderItem", b =>
        {
            b.HasOne("OrderFlow.Api.Models.Order", "Order").WithMany("Items").HasForeignKey("OrderId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne("OrderFlow.Api.Models.Product", "Product").WithMany("OrderItems").HasForeignKey("ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.Navigation("Order");
            b.Navigation("Product");
        });

        modelBuilder.Entity("OrderFlow.Api.Models.Invoice", b =>
        {
            b.HasOne("OrderFlow.Api.Models.Order", "Order").WithOne("Invoice").HasForeignKey("OrderFlow.Api.Models.Invoice", "OrderId").OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.Navigation("Order");
        });
    }
}
