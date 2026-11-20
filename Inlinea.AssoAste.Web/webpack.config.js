// Importazione dei plugin necessari
const { PurgeCSSPlugin } = require('purgecss-webpack-plugin');
const glob = require('glob');
const path = require('path');
const MiniCssExtractPlugin = require('mini-css-extract-plugin');
const RemoveEmptyScriptsPlugin = require("webpack-remove-empty-scripts");
const TerserPlugin = require('terser-webpack-plugin');
const CssMinimizerPlugin = require('css-minimizer-webpack-plugin');

// Percorso base del tema, usato da PurgeCSS per cercare i file da analizzare
const PATHS = {
    theme: path.join(__dirname, './')
};


//console.log(glob.sync('Views/**/*.cshtml', { nodir: true }));



// Esportazione della configurazione webpack come funzione per gestire modalità sviluppo/produzione
module.exports = (env, argv) => {
    // Determina se la build è in produzione
    const isProduction = argv.mode === 'production';

    return {
        // Entry point: i file principali da processare (JS e SCSS)
        entry: {
            main: path.resolve(__dirname, 'src', 'js', 'main.js'),         // JS principale
            'main-style': path.resolve(__dirname, 'src', 'scss', 'main.scss'), // SCSS principale
        },
        // Dove salvare i file generati e come chiamarli
        output: {
            path: path.resolve(__dirname, 'wwwroot', 'assets', isProduction ? 'dist' : 'dev'), // Cartella di output
            filename: 'js/[name]' + (isProduction ? '.min' : '') + '.js',          // Nome file JS (minificato in produzione)
            clean: false // Pulisce la cartella di output prima di ogni build
            //clean: {
            //    keep: [
            //        'css/**',
            //        'js/**',
            //        'critical.css',
            //        'critical-mobile.css',
            //        'index.html',
            //    ]
            //}
        },
        // Source map solo in sviluppo per facilitare il debug
        devtool: isProduction ? false : 'source-map',
        // Regole per processare i vari tipi di file
        module: {
            rules: [
                {
                    test: /\.js$/,                // Tutti i file .js
                    exclude: /node_modules/,      // Esclude la cartella node_modules
                    use: { loader: 'babel-loader' } // Usa Babel per la compatibilità JS
                },
                {
                    test: /\.ts$/,                // Tutti i file .ts (TypeScript)
                    exclude: /node_modules/,
                    use: { loader: 'ts-loader' }  // Usa ts-loader per TypeScript
                },
                {
                    test: /\.scss$/,              // Tutti i file .scss
                    use: [
                        MiniCssExtractPlugin.loader, // Estrae il CSS in file separati
                        {
                            loader: 'css-loader',     // Interpreta @import e url() nel CSS
                            options: {
                                sourceMap: !isProduction,
                                url: false
                            }
                        },
                        {
                            loader: 'sass-loader',    // Compila SCSS in CSS
                            options: {
                                sourceMap: !isProduction,
                                sassOptions: { quietDeps: true }
                            }
                        }
                    ]
                }
            ]
        },
        // Permette di importare file .ts e .js senza specificare l'estensione
        resolve: {
            extensions: ['.ts', '.js'],
        },
        // Ignora alcuni warning del sass-loader
        ignoreWarnings: [
            { module: /sass-loader/ }
        ],
        // Ottimizzazione: minifica JS e CSS solo in produzione
        optimization: {
            minimize: isProduction,
            minimizer: [
                new TerserPlugin({
                    terserOptions: { format: { comments: false } }, // Rimuove i commenti
                    extractComments: false, // Non estrae i commenti in file separati
                }),
                new CssMinimizerPlugin(), // Minifica il CSS
            ],
        },
        // Plugin aggiuntivi
        plugins: [
            new RemoveEmptyScriptsPlugin(), // Rimuove eventuali script vuoti generati da webpack
            new MiniCssExtractPlugin({
                filename: 'css/[name]' + (isProduction ? '.min' : '') + '.css', // Nome file CSS (minificato in produzione)
            }),
            // PurgeCSS solo in produzione: rimuove le classi CSS inutilizzate
            ...(isProduction ? [
                new PurgeCSSPlugin({
                    paths: glob.sync(`${PATHS.theme}/**/*.{php,js,cshtml}`, { nodir: true }), // Cerca le classi usate in tutti i file PHP, JS e CSHTML
                    safelist: {
                        standard: [
                            /^swiper/, // Mantiene tutte le classi che iniziano con "swiper"
                            /^is-/,    // Mantiene tutte le classi che iniziano con "is-"
                            // Mantiene queste classi specifiche
                            'show', 'active', 'open', 'form-control', 'form-check', 'col-md-6',
                            'form-check-input', 'form-check-label', 'wpcf7', 'init',
                            'wpcf7-response-output', 'screen-reader-response', 'scrolled',
                            'langSwitch', 'wpml-ls-statics-shortcode_actions'
                        ],
                    },
                })
            ] : [])
        ],
        // Modalità: produzione o sviluppo
        mode: isProduction ? 'production' : 'development',
    }
};