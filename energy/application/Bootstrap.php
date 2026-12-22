<?php

class Bootstrap extends Zend_Application_Bootstrap_Bootstrap
{
    /*protected function _initDoctype()
    {
        $this->bootstrap('view');
        $view = $this->getResource('view');
        $view->doctype('XHTML1_STRICT');
    } */
   protected function _initViewHelpers()
   {
    $view = $this->bootstrap('view')->getResource('view');
    $view->doctype('XHTML1_TRANSITIONAL');

    $view->headMeta()->appendHttpEquiv('Content-Type','text/html; charset=cp1251')
                     ->appendHttpEquiv('X-UA-Compatible','IE=EmulateIE11')
                     ->appendHttpEquiv('X-UA-Compatible','IE=11')
                     ->appendHttpEquiv('Content-Language', 'ru-RU')
                     ->appendHttpEquiv('Refresh','1800');
    $view->headTitle('Учет потребления электроэнергии');
    $view->addHelperPath('Zend/Dojo/View/Helper/', 'Zend_Dojo_View_Helper');
    //*Zend_Dojo_View_Helper_Dojo::setUseDeclarative();
    //Zend_Dojo::enableView($view);
    $viewRenderer = Zend_Controller_Action_HelperBroker::getStaticHelper('viewRenderer');
    $viewRenderer->setView($view);
    $view->dojo()->enable();
   }


}

