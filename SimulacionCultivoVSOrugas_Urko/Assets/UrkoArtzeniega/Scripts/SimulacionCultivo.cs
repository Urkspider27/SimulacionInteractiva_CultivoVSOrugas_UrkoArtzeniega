using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

public enum EstadoCelda
{
    Sano,
    Atacado,
    Calendula,
    Muerto
}

public class SimulacionCultivo : MonoBehaviour
{
    public int ancho = 100;
    public int alto = 60;
    public float tiempoEntrePasos = 0.1f;

    public RawImage imagenSimulacion;
    public Slider floresSlider;
    public Slider orugasSlider;
    public Slider calorSlider;
    public Button reiniciarBtn;

    public Color colorSano = new Color(0.55f, 0.85f, 0.25f);
    public Color colorAtacado = new Color(0.15f, 0.55f, 0.2f);
    public Color colorCalendula = new Color(1f, 0.5f, 0.1f);
    public Color colorMuerto = new Color(0.85f, 0.15f, 0.15f);

    public float danoOruga = 10f;
    public float probContagio = 0.15f;
    public int radioProteccion = 4;

    private EstadoCelda[,] estados;
    private float[,] vida;
    private bool[,] protegido;
    private bool[,] salvada;

    // Arrays extra para que los cambios se apliquen todos a la vez al final del turno
    private EstadoCelda[,] nuevosEstados;
    private float[,] nuevaVida;

    private Texture2D textura;
    private float temporizador;

    // Marcadores para ver cuanto tarda cada parte en el Profiler
    private static readonly ProfilerMarker markerPaso = new ProfilerMarker("Simulacion.Paso");
    private static readonly ProfilerMarker markerPintar = new ProfilerMarker("Simulacion.Pintar");

    private void Start()
    {
        floresSlider.minValue = 0;
        floresSlider.maxValue = 150;
        floresSlider.wholeNumbers = true;
        floresSlider.value = 15;

        orugasSlider.minValue = 1;
        orugasSlider.maxValue = 150;
        orugasSlider.wholeNumbers = true;
        orugasSlider.value = 25;

        calorSlider.minValue = 0;
        calorSlider.maxValue = 100;
        calorSlider.value = 30;

        reiniciarBtn.onClick.AddListener(Reiniciar);

        // Crea la textura; Point en teoria es una función que sirve para que los pixeles no se vean borrosos
        textura = new Texture2D(ancho, alto);
        textura.filterMode = FilterMode.Point;
        imagenSimulacion.texture = textura;

        Reiniciar();
    }

    // Avanza la simulacion cada cierto tiempo (0.1 segs) en vez de a cada frame pa que no sea demasiado rapida
    private void Update()
    {
        temporizador += Time.deltaTime;
        if (temporizador >= tiempoEntrePasos)
        {
            temporizador = 0f;
            AvanzarPaso();
            PintarTextura();
        }
    }

    public void Reiniciar()
    {
        estados = new EstadoCelda[ancho, alto];
        vida = new float[ancho, alto];
        protegido = new bool[ancho, alto];
        salvada = new bool[ancho, alto];

        nuevosEstados = new EstadoCelda[ancho, alto];
        nuevaVida = new float[ancho, alto];

        // Inicializamos las celdas de cultivos con 100 de vida
        for (int x = 0; x < ancho; x++)
        {
            for (int y = 0; y < alto; y++)
            {
                estados[x, y] = EstadoCelda.Sano;
                vida[x, y] = 100f;
                protegido[x, y] = false;
                salvada[x, y] = false;
            }
        }

        // pone primero las florescalendual y luego orugas iniciales
        Colocar(Mathf.RoundToInt(floresSlider.value), EstadoCelda.Calendula);
        Colocar(Mathf.RoundToInt(orugasSlider.value), EstadoCelda.Atacado);

        PintarTextura();
    }

    private void Colocar(int cantidad, EstadoCelda tipo)
    {
        int puestas = 0;
        while (puestas < cantidad)
        {
            int x = Random.Range(0, ancho);
            int y = Random.Range(0, alto);

            if (estados[x, y] == EstadoCelda.Sano)
            {
                estados[x, y] = tipo;
                if (tipo == EstadoCelda.Calendula)
                {
                    ProtegerZona(x, y);
                }
                puestas++;
            }
        }
    }

    // Funcion que maarca un cuadrado alrededor de la calendula como zona con avispas
    private void ProtegerZona(int cx, int cy)
    {
        for (int dx = -radioProteccion; dx <= radioProteccion; dx++)
        {
            for (int dy = -radioProteccion; dy <= radioProteccion; dy++)
            {
                int nx = cx + dx;
                int ny = cy + dy;
                if (nx >= 0 && nx < ancho && ny >= 0 && ny < alto)
                {
                    protegido[nx, ny] = true;
                }
            }
        }
    }

    private void AvanzarPaso()
    {
        using (markerPaso.Auto())
        {
            // El calor (de 0 a 100) multiplica el danio a las plantas entre x1 y x3
            float extraCalor = 1f + (calorSlider.value / 100f) * 2f;

            for (int x = 0; x < ancho; x++)
            {
                for (int y = 0; y < alto; y++)
                {
                    nuevosEstados[x, y] = estados[x, y];
                    nuevaVida[x, y] = vida[x, y];

                    // Si la celda esta siendo atacada, le quita vida.
                    // y si la avispa la ha salvado, se queda en estado daniado (verde oscuro) pero sin perder mas vida
                    if (estados[x, y] == EstadoCelda.Atacado)
                    {
                        if (salvada[x, y])
                        {
                            continue;
                        }

                        float dano = danoOruga * extraCalor;
                        nuevaVida[x, y] = vida[x, y] - dano;
                        if (nuevaVida[x, y] <= 0f)
                        {
                            nuevaVida[x, y] = 0f;
                            nuevosEstados[x, y] = EstadoCelda.Muerto;
                        }
                    }
                    // Si esta sana y tiene alguna casilla cercana atacada, puede contagiarse
                    else if (estados[x, y] == EstadoCelda.Sano)
                    {
                        if (TieneVecinoAtacado(x, y))
                        {
                            float prob = probContagio;
                            if (protegido[x, y])
                            {
                                prob = prob * 0.2f;
                            }

                            if (Random.value < prob)
                            {
                                nuevosEstados[x, y] = EstadoCelda.Atacado;

                                // Si esta protegida, la avispa salva la mayoria pero no el 100%
                                // Con calor 0 salva el 65%, con calor 100 solo el 30%
                                if (protegido[x, y])
                                {
                                    float probSalvar = 0.65f - (calorSlider.value / 100f) * 0.35f;
                                    if (Random.value < probSalvar)
                                    {
                                        salvada[x, y] = true;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // Guarda los nuevos valores de vuelta en los arrays principales
            for (int x = 0; x < ancho; x++)
            {
                for (int y = 0; y < alto; y++)
                {
                    estados[x, y] = nuevosEstados[x, y];
                    vida[x, y] = nuevaVida[x, y];
                }
            }
        }
    }

    // Revisa las 8 casillas de alrededor (sin contarse a si misma)
    private bool TieneVecinoAtacado(int x, int y)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;

                int nx = x + dx;
                int ny = y + dy;
                if (nx >= 0 && nx < ancho && ny >= 0 && ny < alto)
                {
                    if (estados[nx, ny] == EstadoCelda.Atacado)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    // Pinta cada celda en la textura segun su estado y aplica los cambios
    private void PintarTextura()
    {
        using (markerPintar.Auto())
        {
            for (int x = 0; x < ancho; x++)
            {
                for (int y = 0; y < alto; y++)
                {
                    Color c = colorSano;
                    if (estados[x, y] == EstadoCelda.Atacado) c = colorAtacado;
                    else if (estados[x, y] == EstadoCelda.Calendula) c = colorCalendula;
                    else if (estados[x, y] == EstadoCelda.Muerto) c = colorMuerto;

                    textura.SetPixel(x, y, c);
                }
            }
            textura.Apply();
        }
    }
}