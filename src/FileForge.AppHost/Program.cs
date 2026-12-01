using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);
builder.Configuration.AddUserSecrets<Program>();

var postgresPassword = builder.AddParameter("postgres-password", secret: true);
var rabbitUser = builder.AddParameter("rabbitmq-user", secret: true);
var rabbitPassword = builder.AddParameter("rabbitmq-password", secret: true);

var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithImageTag("17")
    .WithHostPort(5432)
    .WithDataVolume("fileforge-postgres-data")
    .AddDatabase("fileforge");

var rabbitMq = builder.AddRabbitMQ("rabbitmq", userName: rabbitUser, password: rabbitPassword)
    .WithDataVolume("fileforge-rabbitmq-data")
    .WithManagementPlugin();

builder.AddProject<Projects.FileForge_Api>("fileforge-api")
    .WithReference(postgres)
    .WithReference(rabbitMq)
    .WaitFor(postgres)
    .WaitFor(rabbitMq);

builder.Build().Run();
