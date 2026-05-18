using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Nodes.Core;
using System.Threading.Tasks;

namespace AdventureGraph.Shared.Nodes
{
    /// <summary>Test node with a complex-type property to demonstrate nested editor.</summary>
    public class TestComplexNode : Node, IExecutionNode
    {
        [Property("Test Data")]
        public Property<TestComplexType> TestData => GetProperty<TestComplexType>();

        [In]
        public Connection<Execution> Execute => GetConnection<Execution>();

        [Outs]
        public Connections<Execution> OnFinish => GetConnections<Execution>();

        public override string DefaultTitle => "Test Complex";

        public Task OnExecuteAsync(GraphExecutionContext context)
        {
            return Task.CompletedTask;
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
