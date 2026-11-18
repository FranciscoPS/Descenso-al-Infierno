using System.Runtime.CompilerServices;

// Los tests de EditMode viven en Assets/Tests/EditMode/Editor y compilan en el ensamblado
// predefinido Assembly-CSharp-Editor (el juego no usa .asmdef, y un .asmdef no puede
// referenciar Assembly-CSharp). Con esto pueden probar las clases `internal` del dominio
// (DamageResolver, GlassCannonResolution) sin reflexión. En un build de jugador el
// ensamblado no existe y el atributo no tiene efecto.
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
