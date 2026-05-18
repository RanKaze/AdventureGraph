using System.Threading.Tasks;

namespace AdventureGraph.Shared.Nodes.Core
{
    public interface IExecutionNode
    {
        Task OnExecuteAsync(GraphExecutionContext context);
    }
}
