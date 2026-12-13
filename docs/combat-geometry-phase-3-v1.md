# Geometría autoritativa de combate — fase 3

**Estado:** perfiles locales, transformación espacial y generación determinista de candidatos geométricos implementados. La aplicación del daño continúa separada y pasa por el scheduler y el coordinador central de impactos.

## Primitivas geométricas

- Esfera y cápsula en coordenadas de mundo.
- Intersecciones esfera-esfera, esfera-cápsula y cápsula-cápsula.
- Contacto tangencial incluido.
- Barrido lineal de esfera representado por cápsula.
- Aritmética decimal; sin motor físico ni coma flotante binaria.

## Perfiles configurables

CombatCollisionProfile agrupa una colección inmutable de formas locales explícitas:

- CombatLocalSphere: centro y radio.
- CombatLocalCapsule: extremos del segmento y radio.

Los perfiles aceptan colecciones vacías, que deshabilitan la detección para ese perfil. No existen tamaños, formas, offsets ni alcances predeterminados. El contenido debe declarar tanto geometría ofensiva como geometría corporal del objetivo.

## Transformación local a mundo

Los puntos locales se transforman con la posición y orientación planar autoritativas del combatiente:

- X local positivo sigue el vector Right.
- Z local positivo sigue el vector Forward.
- Y local conserva la vertical.
- El origen local se traslada a CombatantSpatialState.Position.

La transformación es determinista y usa decimal; no requiere ángulos ni trigonometría.

## Generación de contactos

CombatGeometryContactDetector.FindContacts recibe la instantánea de una acción, perfiles y estados espaciales. Solo produce candidatos cuando:

1. La acción pertenece al atacante indicado.
2. La acción es ofensiva o un arte de combate.
3. La hitbox está en su ventana activa.
4. Los perfiles contienen formas explícitas.
5. Al menos una pareja de formas intersecta.

Cada candidato identifica atacante, defensor, instancia de acción e índices de las formas que hicieron contacto. El orden es estable: índice de forma ofensiva y después índice de forma corporal.

El runtime ofrece AdvanceAndProcessGeometryScheduled para cerrar el recorrido en un solo paso. Recibe solicitudes con los perfiles ofensivo y corporal; avanza el reloj compartido, la simulación espacial y el scheduler, y evalúa la geometría con los estados del tick resultante justo antes de resolver el impacto. Rechaza la solicitud si no hay intersección o si la instancia de acción no coincide. Después mantiene las validaciones de propietario, categoría y ventana temporal, y entrega el impacto al coordinador central. Los candidatos geométricos no aplican daño por sí mismos.

AdvanceAndProcessScheduled se conserva como ruta compatible para adaptadores que ya validan el contacto por su cuenta. AdvanceAndProcessGeometryScheduled es la ruta recomendada cuando la geometría explícita debe ser la autoridad de contacto.

## Límites deliberados

- No se inventan dimensiones para cuerpos, armas, escudos ni técnicas.
- No se asignan perfiles automáticamente a entidades.
- No hay barrido de cápsulas móviles ni interpolación de rotación.
- No hay obstáculos, suelo, navegación, resolución de penetración ni broad-phase.
- No se implementan Dodge/Jump espacial ni COMBAT-006.
- No se cambia COMBAT-002, la defensa, las ventanas temporales, las cancelaciones ni el coordinador de impactos.
- La geometría no sustituye las validaciones de acción ni aplica daño por sí misma.

## Contrato para contenido y adaptadores

El contenido proporciona perfiles ofensivos y corporales. El adaptador obtiene la instantánea de acción activa y los estados espaciales autoritativos del mismo tick, llama al detector y utiliza los candidatos para preparar las solicitudes programadas. La resolución final sigue perteneciendo al runtime headless y al coordinador de impactos.
