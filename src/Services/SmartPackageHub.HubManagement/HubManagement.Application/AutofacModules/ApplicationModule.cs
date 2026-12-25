using Autofac;
using AutoMapper;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Retention.Services;
using MediatR;
using MediatR.NotificationPublishers;
using Microsoft.Extensions.Logging.Abstractions;
using System.Reflection;
using System.Diagnostics.CodeAnalysis;

namespace BankingApp.AccountManagement.Infrastructure.AutofacModules
{
    [ExcludeFromCodeCoverage]
    public sealed class ApplicationModule : Autofac.Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterAssemblyTypes(typeof(IMediator).GetTypeInfo().Assembly)
                .Where(e => e != typeof(TaskWhenAllPublisher))
                .AsImplementedInterfaces();

            // Register the DomainEventHandler classes (they implement INotificationHandler<>) in assembly
            builder.RegisterAssemblyTypes(ThisAssembly)
                .AsClosedTypesOf(typeof(INotificationHandler<>))
                .AsSelf();

            // Register the Command and Query handler classes (they implement IRequestHandler<>)
            builder.RegisterAssemblyTypes(ThisAssembly)
                .AsClosedTypesOf(typeof(IRequestHandler<,>))
                .AsSelf();

            builder.RegisterType<ResidentConsentService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<ResidentSoftEraseService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<ResidentOperationalPiiPurgeService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<HubManagement.Application.Societies.Services.SocietyAccessService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<HubManagement.Application.Support.Services.SupportTicketSlaService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<HubManagement.Application.Support.Services.AdminSupportQueueService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<HubManagement.Application.Societies.Services.SocietiesListCache>()
                .AsSelf()
                .SingleInstance();

            builder.RegisterType<HubManagement.Application.Societies.Services.SocietyOffboardService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<HubManagement.Application.Analytics.Services.SensitiveAuditWriter>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<HubManagement.Application.Analytics.Services.ResidentDataExportTicketStore>()
                .AsSelf()
                .SingleInstance();

            builder.RegisterType<HubManagement.Application.Analytics.Services.ResidentDataExportService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<DeliveredPackageRetentionService>()
                .AsSelf()
                .InstancePerLifetimeScope();

            builder.RegisterType<OtpRetentionPurgeService>()
                .AsSelf()
                .InstancePerLifetimeScope();

// Register Automapper profiles
            var config = new MapperConfiguration(cfg =>
            {
                cfg.AddMaps(ThisAssembly);
            }, NullLoggerFactory.Instance);
            config.AssertConfigurationIsValid();

            builder.Register(c => config)
                .AsSelf()
                .SingleInstance();

            builder.Register(c =>
            {
                var ctx = c.Resolve<IComponentContext>();
                var mapperConfig = c.Resolve<MapperConfiguration>();
                return mapperConfig.CreateMapper(ctx.Resolve);
            }).As<IMapper>()
              .SingleInstance();
        }
    }
}
