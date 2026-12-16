using System;

namespace InstrumentedRabbitMqDotNetClient
{
    internal class RabbitMQConfiguration
    {
        public string Host { get; set; }

        public string User { get; set; }

        public string Password { get; set; }

        public string Exchange { get; set; }

        public string QueueName { get; set; }

        /// <summary>
        /// The exchange and the queue (both have this name) that receive a message whose handler failed.
        /// </summary>
        public string DeadLetterName => $"{QueueName}.dead-letter";

        public Uri Uri => new Uri($"amqp://{Host}");
    }
}