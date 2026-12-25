using Xunit.Sdk;
using Xunit.v3;

// Una de las pruebas ocupa el cierre que impide dos instalaciones a la vez.
[assembly: Parallelization(Mode = ParallelMode.None)]
