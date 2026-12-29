using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Domains.Abstractions.DomainEvents;
using SmartPackageHub.Domains.Abstractions.Entities;

namespace SmartPackageHub.HubManagement.Infrastructure.Repositories
{
    public sealed class UnitOfWork : IUnitOfWork
    {
        private readonly HubDbContext _context;
        private readonly IMediator _mediator;
        private IDbContextTransaction? _transaction;

        public UnitOfWork(HubDbContext context,
            IMediator mediator)
        {
            _context = context;
            _mediator = mediator;
        }

        public async Task<bool> CommitAsync(CancellationToken cancellationToken = default)
        {
            // Dispatch Domain Events collection. 
            // Right BEFORE committing data (EF SaveChanges) into the DB will make a single transaction including  
            // side effects from the domain event handlers which are using the same DbContext with "InstancePerLifetimeScope" or "scoped" lifetime
            // Integration Events will be stored in the IntegrationEventOutbox ready to be published later
            await DispatchEventsAsync().ConfigureAwait(false);

            // After executing this line all the changes (from any Command Handler and Domain Event Handlers) 
            // performed through the DbContext will be committed
            try
            {
                await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await RollbackActiveTransactionAsync(cancellationToken).ConfigureAwait(false);
                throw new ConcurrentUpdateException(
                    "The package was updated by another operator.",
                    ex);
            }

            await CommitActiveTransactionAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }

        public async Task<TResult> ExecuteWithSocietyShelfLockAsync<TResult>(
            Guid societyId,
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(action);
            if (_transaction is not null)
                throw new InvalidOperationException("A shelf allocation transaction is already active.");

            _transaction = await _context.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);
            try
            {
                // Transaction-scoped lock: released on commit or rollback, and shared across API instances.
                var societyKey = societyId.ToString("D");
                await _context.Database
                    .SqlQueryRaw<int>(
                        """
                        SELECT 1 AS "Value"
                        FROM (SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))) AS acquired
                        """,
                        societyKey)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

                var result = await action(cancellationToken).ConfigureAwait(false);
                await CommitActiveTransactionAsync(cancellationToken).ConfigureAwait(false);
                return result;
            }
            catch
            {
                await RollbackActiveTransactionAsync(cancellationToken).ConfigureAwait(false);
                throw;
            }
        }

        private async Task CommitActiveTransactionAsync(CancellationToken cancellationToken)
        {
            if (_transaction is null)
                return;

            await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
        }

        private async Task RollbackActiveTransactionAsync(CancellationToken cancellationToken)
        {
            if (_transaction is null)
                return;

            await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
        }

        private async Task DispatchEventsAsync()
        {
            var processedDomainEvents = new List<DomainEvent>();
            var unprocessedDomainEvents = GetDomainEvents();
            // this is needed incase another DomainEvent is published from a DomainEventHandler
            while (unprocessedDomainEvents.Count > 0)
            {
                await DispatchDomainEventsAsync(unprocessedDomainEvents).ConfigureAwait(false);
                processedDomainEvents.AddRange(unprocessedDomainEvents);
                unprocessedDomainEvents = GetDomainEvents()
                                            .Where(e => !processedDomainEvents.Contains(e))
                                            .ToList();
            }

            ClearDomainEvents();
        }

        private List<DomainEvent> GetDomainEvents()
        {
            var aggregateRoots = GetTrackedAggregateRoots();
            return aggregateRoots
                .SelectMany(x => x.DomainEvents)
                .ToList();
        }

        private List<EntityBase> GetTrackedAggregateRoots()
        {
            return _context.ChangeTracker
                .Entries<EntityBase>()
                .Where(x => x.Entity.DomainEvents != null && x.Entity.DomainEvents.Count > 0)
                .Select(e => e.Entity)
                .ToList();
        }

        private async Task DispatchDomainEventsAsync(List<DomainEvent> domainEvents)
        {
            foreach (var domainEvent in domainEvents)
            {
                await _mediator.Publish(domainEvent).ConfigureAwait(false);
            }
        }

        private void ClearDomainEvents()
        {
            var aggregateRoots = GetTrackedAggregateRoots();
            aggregateRoots.ForEach(aggregate => aggregate.ClearDomainEvents());
        }

        public void Dispose()
        {
            if (_transaction is not null)
            {
                _transaction.Rollback();
                _transaction.Dispose();
                _transaction = null;
            }

            _context.Dispose();
        }
    }
}
