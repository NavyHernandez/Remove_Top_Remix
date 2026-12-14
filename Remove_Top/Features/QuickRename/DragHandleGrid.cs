using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace Remove_Top.Features.QuickRename
{
    /// <summary>
    /// Panel que envuelve el icono de documento de cada fila y muestra el
    /// cursor de mano al pasar por encima, indicando que la canción se puede
    /// arrastrar para moverla arriba o abajo (reorden por arrastre del ListView).
    /// Se deriva de <see cref="Grid"/> porque <c>Border</c> es sellado.
    /// </summary>
    public sealed class DragHandleGrid : Grid
    {
        public DragHandleGrid()
        {
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
        }
    }
}
