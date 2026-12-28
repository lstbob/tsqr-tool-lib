# Requirements

- REQ-1 (event): When the database fails the commit with a temporary error, the DapperUnitOfWork shall throw that error from SaveChangesAsync.
- REQ-2 (unwanted): If a commit fails, then the DapperUnitOfWork shall make no further commit attempt.
- REQ-3 (unwanted): If a commit fails, then the DapperUnitOfWork shall release the transaction and the connection.
- REQ-4 (unwanted): If a commit fails, then the DapperUnitOfWork shall store no row of the failed transaction.
- REQ-5 (event): When SaveChangesAsync is called without an open transaction, the DapperUnitOfWork shall return without throwing.
- REQ-6 (event): When SaveChangesAsync is called with an open transaction and the commit succeeds, the DapperUnitOfWork shall commit the transaction once and release it.
