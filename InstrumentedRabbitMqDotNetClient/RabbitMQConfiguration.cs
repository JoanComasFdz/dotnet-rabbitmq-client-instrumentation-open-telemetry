namespace InstrumentedRabbitMqDotNetClient
{
    internal sealed class RabbitMQConfiguration
    {
        public required string Host { get; init; }

        public required string User { get; init; }

        public required string Password { get; init; }

        public required string Exchange { get; init; }

        public required string QueueName { get; init; }

        /// <summary>
        /// The exchange and the queue (both have this name) that receive a message whose handler failed.
        /// </summary>
        public string DeadLetterName => $"{QueueName}.dead-letter";
    }
}