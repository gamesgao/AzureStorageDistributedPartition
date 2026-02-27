namespace DistributedLock
{
    public enum LockAcquireType
    {
        Shared, // multiple readers
        Exclusive // single writer
    }
}
