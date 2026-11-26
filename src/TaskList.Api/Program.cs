using TaskList.Api.Hosting;

var builder = WebApplication.CreateBuilder(args);
builder.AddTaskList();

var app = builder.Build();
app.UseTaskList();
app.Run();

public partial class Program;
